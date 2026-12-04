using AndroidX.Camera.Camera2.InterOp;
using AndroidX.Camera.Core;
using AndroidX.Camera.Core.ResolutionSelector;
using AndroidX.Camera.Lifecycle;
using AndroidX.Core.Content;
using AndroidX.Lifecycle;
using Java.Util.Concurrent;
using Microsoft.Maui.Storage;
using Bitmap = Android.Graphics.Bitmap;
using Matrix = Android.Graphics.Matrix;
using PreviewView = AndroidX.Camera.View.PreviewView;

namespace PunchKioskMobile;

internal sealed class UsbCameraPreview(Image preview, Func<PreviewView> createFallback, int rotationDegrees, bool mirror) : IDisposable
{
    private sealed record Frame(byte[] Jpeg, long Timestamp);

    private ProcessCameraProvider? _provider;
    private ImageAnalysis? _analysis;
    private Preview? _fallback;
    private PreviewView? _fallbackView;
    private readonly TaskCompletionSource _firstFrame = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IExecutorService? _executor;
    private Frame? _latest;
    private long _lastFrameAt;
    private int _updatePending;
    private int _disposed;
    private bool _loggedFrameError;
    private byte[] _rgba = [];
    private int[] _pixels = [];

    public async Task StartAsync(string deviceId, CancellationToken token)
    {
        var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("Camera activity unavailable.");
        using var future = ProcessCameraProvider.GetInstance(activity);
        var ready = new TaskCompletionSource<ProcessCameraProvider>(TaskCreationOptions.RunContinuationsAsynchronously);
        future.AddListener(new Java.Lang.Runnable(() =>
        {
            if (token.IsCancellationRequested)
                return;
            try
            {
                ready.TrySetResult((ProcessCameraProvider)future.Get()!);
            }
            catch (Exception ex)
            {
                ready.TrySetException(ex);
            }
        }), ContextCompat.GetMainExecutor(activity));

        _provider = await ready.Task.WaitAsync(token);
        token.ThrowIfCancellationRequested();
        var selector = _provider.AvailableCameraInfos
            .FirstOrDefault(camera => Camera2CameraInfo.From(camera).CameraId == deviceId)?.CameraSelector
            ?? throw new InvalidOperationException("USB webcam is no longer available.");
        using var size = new Android.Util.Size(640, 480);
        using var strategy = new ResolutionStrategy(size, ResolutionStrategy.FallbackRuleClosestLowerThenHigher);
        using var resolution = new ResolutionSelector.Builder().SetResolutionStrategy(strategy).Build();
        try
        {
            _analysis = new ImageAnalysis.Builder()
                .SetResolutionSelector(resolution)
                .SetBackpressureStrategy(ImageAnalysis.StrategyKeepOnlyLatest)
                .SetOutputImageFormat(ImageAnalysis.OutputImageFormatRgba8888)
                .Build();
            _executor = Executors.NewSingleThreadExecutor() ?? throw new InvalidOperationException("Camera executor unavailable.");
            _analysis.SetAnalyzer(_executor, new Analyzer(this));
            _provider.BindToLifecycle((ILifecycleOwner)activity, selector, _analysis);
            await _firstFrame.Task.WaitAsync(TimeSpan.FromSeconds(2), token);
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            System.Diagnostics.Debug.WriteLine($"[USB camera] Frame stream unavailable; trying native preview: {ex}");
            StopAnalysis();
            preview.IsVisible = false;
            var fallbackView = createFallback();
            _fallbackView = fallbackView;
            _fallback = new Preview.Builder().SetResolutionSelector(resolution).Build();
            _fallback.SetSurfaceProvider(fallbackView.SurfaceProvider);
            _provider.BindToLifecycle((ILifecycleOwner)activity, selector, _fallback);
        }
    }

    private void ReadFrame(IImageProxy image)
    {
        try
        {
            var now = Environment.TickCount64;
            if (Volatile.Read(ref _disposed) != 0 || now - _lastFrameAt < 125)
                return;

            _lastFrameAt = now;
            var plane = image.GetPlanes()[0];
            var buffer = plane.Buffer;
            var width = image.Width;
            var height = image.Height;
            var rowStride = plane.RowStride;
            var byteCount = (height - 1) * rowStride + width * 4;
            if (_rgba.Length != byteCount)
                _rgba = new byte[byteCount];
            if (_pixels.Length != width * height)
                _pixels = new int[width * height];

            buffer.Get(_rgba);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = y * rowStride + x * 4;
                    _pixels[y * width + x] = unchecked((int)0xff000000) | _rgba[i] << 16 | _rgba[i + 1] << 8 | _rgba[i + 2];
                }
            }

            using var bitmap = Bitmap.CreateBitmap(_pixels, width, height, Bitmap.Config.Argb8888!)
                ?? throw new InvalidOperationException("Cannot create USB preview frame.");
            using var matrix = new Matrix();
            matrix.PostRotate((image.ImageInfo.RotationDegrees + rotationDegrees) % 360);
            if (mirror)
                matrix.PostScale(-1, 1);
            var rotated = Bitmap.CreateBitmap(bitmap, 0, 0, width, height, matrix, true);
            try
            {
                using var stream = new MemoryStream();
                if (!rotated.Compress(Bitmap.CompressFormat.Jpeg!, 85, stream))
                    return;

                Volatile.Write(ref _latest, new Frame(stream.ToArray(), now));
            }
            finally
            {
                if (!ReferenceEquals(rotated, bitmap))
                    rotated.Dispose();
            }

            if (Interlocked.Exchange(ref _updatePending, 1) == 0)
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    Interlocked.Exchange(ref _updatePending, 0);
                    if (Volatile.Read(ref _disposed) == 0 && Volatile.Read(ref _latest) is { } frame)
                    {
                        preview.Source = ImageSource.FromStream(() => new MemoryStream(frame.Jpeg, writable: false));
                        _firstFrame.TrySetResult();
                    }
                });
        }
        catch (Exception ex)
        {
            if (!_loggedFrameError)
            {
                _loggedFrameError = true;
                System.Diagnostics.Debug.WriteLine($"USB camera frame: {ex}");
                _firstFrame.TrySetException(ex);
            }
        }
        finally
        {
            image.Close();
        }
    }

    public async Task<string?> CaptureAsync()
    {
        if (_fallbackView is { } native)
            return await MainThread.InvokeOnMainThreadAsync(() => CaptureFallbackAsync(native));

        var frame = Volatile.Read(ref _latest);
        if (Volatile.Read(ref _disposed) != 0 || frame is null || Environment.TickCount64 - frame.Timestamp > 1500)
            return null;

        var path = Path.Combine(FileSystem.AppDataDirectory, $"punch_{Guid.NewGuid():N}.jpg");
        await File.WriteAllBytesAsync(path, frame.Jpeg);
        return path;
    }

    private async Task<string?> CaptureFallbackAsync(PreviewView native)
    {
        if (Volatile.Read(ref _disposed) != 0 || native.PreviewStreamState.Value is not { } state ||
            !state.Equals(PreviewView.StreamState.Streaming))
            return null;

        using var bitmap = native.Bitmap;
        if (bitmap is null)
            return null;

        using var matrix = new Matrix();
        matrix.PostRotate(rotationDegrees);
        if (mirror)
            matrix.PostScale(-1, 1);
        var rotated = Bitmap.CreateBitmap(bitmap, 0, 0, bitmap.Width, bitmap.Height, matrix, true);
        try
        {
            using var buffer = new MemoryStream();
            if (!rotated.Compress(Bitmap.CompressFormat.Jpeg!, 85, buffer))
                return null;
            var path = Path.Combine(FileSystem.AppDataDirectory, $"punch_{Guid.NewGuid():N}.jpg");
            await File.WriteAllBytesAsync(path, buffer.ToArray());
            return path;
        }
        finally
        {
            if (!ReferenceEquals(rotated, bitmap))
                rotated.Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        StopAnalysis();
        if (_fallback is not null)
        {
            _provider?.Unbind(_fallback);
            _fallback.Dispose();
            _fallback = null;
        }
        _fallbackView = null;
        preview.Source = null;
    }

    private void StopAnalysis()
    {
        _analysis?.ClearAnalyzer();
        if (_analysis is not null)
            _provider?.Unbind(_analysis);
        _executor?.Shutdown();
        _analysis?.Dispose();
        _executor?.Dispose();
        _analysis = null;
        _executor = null;
    }

    private sealed class Analyzer(UsbCameraPreview owner) : Java.Lang.Object, ImageAnalysis.IAnalyzer
    {
        public void Analyze(IImageProxy image) => owner.ReadFrame(image);
    }

}
