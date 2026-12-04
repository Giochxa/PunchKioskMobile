using Android.App;
using Android.Content;
using Android.Hardware.Usb;
using Android.Views;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Storage;
using System.Runtime.Versioning;
using Bitmap = Android.Graphics.Bitmap;
using Matrix = Android.Graphics.Matrix;
using SurfaceTexture = Android.Graphics.SurfaceTexture;
using View = Microsoft.Maui.Controls.View;

namespace PunchKioskMobile;

internal sealed class DirectUsbView : View
{
}

internal sealed class DirectUsbViewHandler : ViewHandler<DirectUsbView, TextureView>
{
    public DirectUsbViewHandler() : base(ViewMapper) { }

    protected override TextureView CreatePlatformView() => new(Context);
}

internal sealed class DirectUsbCamera(TextureView texture, int rotationDegrees, bool mirror) : IDisposable
{
    private const string LibraryClass = "com.punchkioskmobile.usb.UvcBridge";
    private readonly object _nativeLock = new();
    private Java.Lang.Object? _camera;
    private Surface? _surface;
    private TextureListener? _listener;
    private bool _disposed;
    private Task? _stopTask;

    public static UsbDevice? FindDevice(UsbManager manager) =>
        manager.DeviceList?.Values.FirstOrDefault(device =>
            device.DeviceClass == UsbClass.Video ||
            Enumerable.Range(0, device.InterfaceCount)
                .Any(index => device.GetInterface(index)?.InterfaceClass == UsbClass.Video));

    [SupportedOSPlatform("android24.0")]
    public async Task StartAsync(Context context, UsbManager manager, UsbDevice device, CancellationToken token)
    {
        if (!await RequestAccessAsync(context, manager, device, token))
            throw new InvalidOperationException("USB webcam access was not granted.");

        // The .NET worker thread's Java caller can resolve only framework classes
        // unless we explicitly use the APK's class loader.
        var appClassLoader = context.ClassLoader
            ?? throw new InvalidOperationException("App class loader unavailable.");
        var listener = new TextureListener(this);
        texture.SurfaceTextureListener = listener;
        _listener = listener;
        var surfaceTexture = texture.SurfaceTexture ?? await listener.SurfaceReady.Task.WaitAsync(token);
        var surface = new Surface(surfaceTexture);
        await Task.Run(() =>
        {
            lock (_nativeLock)
            {
                _surface = surface;
                if (_disposed || token.IsCancellationRequested)
                {
                    CloseNative();
                    throw new OperationCanceledException(token);
                }

                try
                {
                    using var cameraClass = Java.Lang.Class.ForName(LibraryClass, true, appClassLoader);
                    using var contextClass = Java.Lang.Class.FromType(typeof(Context));
                    using var deviceClass = Java.Lang.Class.FromType(typeof(UsbDevice));
                    using var surfaceClass = Java.Lang.Class.FromType(typeof(Surface));
                    using var open = cameraClass.GetMethod("open", contextClass, deviceClass, surfaceClass);
                    _camera = open.Invoke(null, context, device, surface)
                        ?? throw new InvalidOperationException("Cannot initialize the UVC camera.");
                }
                catch
                {
                    CloseNative();
                    throw;
                }
            }
        });

        await listener.FirstFrame.Task.WaitAsync(TimeSpan.FromSeconds(4), token);
    }


    public async Task<string?> CaptureAsync()
    {
        var bitmap = await MainThread.InvokeOnMainThreadAsync(() =>
            !_disposed && texture.IsAvailable &&
            _listener is { } listener && Environment.TickCount64 - Interlocked.Read(ref listener.LastFrameAt) < 1500
                ? texture.Bitmap : null);
        if (bitmap is null)
            return null;

        return await Task.Run(() =>
        {
            using (bitmap)
            using (var matrix = new Matrix())
            {
                matrix.PostRotate(rotationDegrees);
                if (mirror)
                    matrix.PostScale(-1, 1);
                var rotated = Bitmap.CreateBitmap(bitmap, 0, 0, bitmap.Width, bitmap.Height, matrix, true);
                try
                {
                    using var jpeg = new MemoryStream();
                    if (!rotated.Compress(Bitmap.CompressFormat.Jpeg!, 85, jpeg))
                        return null;
                    var path = Path.Combine(FileSystem.AppDataDirectory, $"punch_{Guid.NewGuid():N}.jpg");
                    File.WriteAllBytes(path, jpeg.ToArray());
                    return path;
                }
                finally
                {
                    if (!ReferenceEquals(rotated, bitmap))
                        rotated.Dispose();
                }
            }
        });
    }

    public void Dispose()
    {
        _ = StopAsync();
    }

    public Task StopAsync()
    {
        if (_stopTask is not null)
            return _stopTask;
        _disposed = true;
        texture.SurfaceTextureListener = null;
        return _stopTask = Task.Run(() =>
        {
            lock (_nativeLock)
                CloseNative();
        });
    }

    private void CloseNative()
    {
        try
        {
            if (_camera is not null)
            {
                using var close = _camera.Class.GetMethod("close");
                close.Invoke(_camera);
            }
        }
        catch (Exception ex)
        {
            Android.Util.Log.Warn("PunchKioskUsb", $"Closing UVC camera: {ex.Message}");
        }
        finally
        {
            _camera?.Dispose();
            _camera = null;
            _surface?.Dispose();
            _surface = null;
        }
    }

    [SupportedOSPlatform("android24.0")]
    private static async Task<bool> RequestAccessAsync(Context context, UsbManager manager, UsbDevice device, CancellationToken token)
    {
        if (manager.HasPermission(device))
            return true;

        var action = $"{context.PackageName}.USB_PERMISSION.{Guid.NewGuid():N}";
        using var receiver = new PermissionReceiver(action, manager, device);
        using var filter = new IntentFilter(action);
        using var intent = new Intent(action).SetPackage(context.PackageName);
        using var pending = PendingIntent.GetBroadcast(context, 0, intent,
            PendingIntentFlags.Immutable | PendingIntentFlags.OneShot);
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            context.RegisterReceiver(receiver, filter, ReceiverFlags.NotExported);
        else
            context.RegisterReceiver(receiver, filter);

        try
        {
            manager.RequestPermission(device, pending);
            return await receiver.Result.Task.WaitAsync(token);
        }
        finally
        {
            pending?.Cancel();
            context.UnregisterReceiver(receiver);
        }
    }

    private sealed class PermissionReceiver(string action, UsbManager manager, UsbDevice device) : BroadcastReceiver
    {
        public TaskCompletionSource<bool> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent?.Action == action)
                Result.TrySetResult(manager.HasPermission(device));
        }
    }

    private sealed class TextureListener(DirectUsbCamera owner) : Java.Lang.Object, TextureView.ISurfaceTextureListener
    {
        public TaskCompletionSource<SurfaceTexture> SurfaceReady { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FirstFrame { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public long LastFrameAt;

        public void OnSurfaceTextureAvailable(SurfaceTexture surface, int width, int height) => SurfaceReady.TrySetResult(surface);
        public void OnSurfaceTextureSizeChanged(SurfaceTexture surface, int width, int height) { }

        public bool OnSurfaceTextureDestroyed(SurfaceTexture surface)
        {
            _ = owner.StopAsync();
            return true;
        }

        public void OnSurfaceTextureUpdated(SurfaceTexture surface)
        {
            Interlocked.Exchange(ref LastFrameAt, Environment.TickCount64);
            FirstFrame.TrySetResult();
        }
    }
}
