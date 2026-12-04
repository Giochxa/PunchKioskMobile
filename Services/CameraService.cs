using CommunityToolkit.Maui.Camera;
using CommunityToolkit.Maui.Views;
using Microsoft.Maui.Storage;

namespace PunchKioskMobile.Services
{
    public class CameraService : ICameraService
    {
        private CameraView? _cameraView;
        private DateTimeOffset? _previewStartedAt;
        private bool _firstCaptureDone;
        private Func<Task<string?>>? _externalCapture;

        public void SetExternalCapture(Func<Task<string?>>? capture) => _externalCapture = capture;

        public void Attach(CameraView cameraView)
        {
            _cameraView = cameraView;
        }

        public void Detach(CameraView cameraView)
        {
            if (ReferenceEquals(_cameraView, cameraView))
                _cameraView = null;
        }

        public void MarkPreviewStarted()
        {
            _previewStartedAt = DateTimeOffset.UtcNow;
            _firstCaptureDone = false;
        }

        public async Task<string?> CapturePhotoAsync()
        {
            try
            {
                if (_externalCapture is { } capture)
                    return await capture();

                var cameraView = _cameraView;
                if (cameraView?.Handler is null)
                    return null;

                const int maxRetries = 3;
                const int captureTimeoutMs = 2500;
                int attempts = 0;

                while (attempts < maxRetries)
                {
                    attempts++;

                    Stream? capturedStream = null;
                    var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                    void Handler(object? sender, MediaCapturedEventArgs e)
                    {
                        try
                        {
                            capturedStream = e.Media;
                            tcs.TrySetResult();
                        }
                        catch (Exception ex)
                        {
                            tcs.TrySetException(ex);
                        }
                        finally
                        {
                            cameraView.MediaCaptured -= Handler;
                        }
                    }

                    cameraView.MediaCaptured += Handler;

                    if (!_firstCaptureDone)
                    {
                        await WaitForPreviewWarmupAsync();
                        _firstCaptureDone = true;
                    }

                    await MainThread.InvokeOnMainThreadAsync(() =>
                    {
                        if (ReferenceEquals(_cameraView, cameraView) && cameraView.Handler is not null)
                            _ = cameraView.CaptureImage(default);
                        else
                            tcs.TrySetResult();
                    });

                    var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(captureTimeoutMs));
                    if (completedTask != tcs.Task)
                    {
                        cameraView.MediaCaptured -= Handler;
                        Console.WriteLine($"[CameraService] Capture timed out on attempt {attempts}. Retrying...");
                        await Task.Delay(150);
                        continue;
                    }

                    await tcs.Task;
                    cameraView.MediaCaptured -= Handler;
                    if (!ReferenceEquals(_cameraView, cameraView))
                        return null;

                    if (capturedStream != null && capturedStream.Length > 100)
                    {
                        var dir = FileSystem.AppDataDirectory;
                        Directory.CreateDirectory(dir);
                        var newPath = Path.Combine(
                            dir,
                            //$"punch_{DateTime.UtcNow + TimeSpan.FromHours(4):yyyyMMdd_HHmmss_fff}.jpg"
                            //$"punch_{DateTime.UtcNow.AddHours(4):yyyyMMdd_HHmmss_fff}.jpg"
                            $"punch_{DateTime.UtcNow.ToLocalTime():yyyyMMdd_HHmmss_fff}.jpg"
                        //$"punch_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}.jpg"
                        );

                        await using var target = File.Create(newPath);
                        await capturedStream.CopyToAsync(target);
                        Console.WriteLine($"[CameraService] ✅ Photo saved to {newPath}");
                        return newPath;
                    }

                    Console.WriteLine($"[CameraService] ⚠️ Empty capture attempt {attempts}. Retrying...");
                    await Task.Delay(150);
                }

                Console.WriteLine("[CameraService] ❌ Capture failed after retries.");
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CameraService] Error: {ex}");
                return null;
            }
        }

        private async Task WaitForPreviewWarmupAsync()
        {
            const int warmupMs = 400;

            if (_previewStartedAt is null)
            {
                await Task.Delay(warmupMs);
                return;
            }

            var elapsedMs = (DateTimeOffset.UtcNow - _previewStartedAt.Value).TotalMilliseconds;
            var remainingMs = warmupMs - elapsedMs;

            if (remainingMs > 0)
                await Task.Delay((int)remainingMs);
        }

    }
}
