using AndroidX.Camera.View;
using Microsoft.Maui.Handlers;

namespace PunchKioskMobile;

internal sealed class UsbFallbackView : View
{
}

internal sealed class UsbFallbackViewHandler : ViewHandler<UsbFallbackView, PreviewView>
{
    public UsbFallbackViewHandler() : base(ViewMapper) { }

    protected override PreviewView CreatePlatformView()
    {
        var preview = new PreviewView(Context);
        if (PreviewView.ImplementationMode.Compatible is { } compatible)
            preview.SetImplementationMode(compatible);
        if (PreviewView.ScaleType.FitCenter is { } fitCenter)
            preview.SetScaleType(fitCenter);
        return preview;
    }
}
