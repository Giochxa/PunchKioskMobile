using CommunityToolkit.Maui.Camera;
using CommunityToolkit.Maui.Views;

namespace PunchKioskMobile.Services
{
    public interface ICameraService
    {
        void Attach(CameraView cameraView);
        void Detach(CameraView cameraView);
        void MarkPreviewStarted();
        void SetExternalCapture(Func<Task<string?>>? capture);
        Task<string?> CapturePhotoAsync();
    }
}
