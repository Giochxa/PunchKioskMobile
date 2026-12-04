using PunchKioskMobile.Services;
using PunchKioskMobile.ViewModels;

namespace PunchKioskMobile.Views.Pages;

public partial class SyncStatusPage : ContentPage
{
    private readonly IKioskHeartbeatService _heartbeat;

    public SyncStatusPage(SyncStatusViewModel viewModel, IKioskHeartbeatService heartbeat)
    {
        InitializeComponent();
        _heartbeat = heartbeat;
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _heartbeat.SetCurrentPage("Settings");
    }

    private void OnSyncedStatusChanged(object sender, EventArgs e)
    {
        if (BindingContext is not SyncStatusViewModel vm)
            return;

        var picker = (Picker)sender;
        switch (picker.SelectedIndex)
        {
            case 0: vm.ShowSyncedOnly = null; break;
            case 1: vm.ShowSyncedOnly = true; break;
            case 2: vm.ShowSyncedOnly = false; break;
        }
    }

    private async void OnThumbnailTapped(object sender, TappedEventArgs e)
    {
        try
        {
            var path = e.Parameter as string;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return;

            PreviewImage.Source = ImageSource.FromFile(path);
            ImagePreviewOverlay.IsVisible = true;
            await ImagePreviewOverlay.FadeTo(1, 200, Easing.CubicInOut);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Preview] Error: {ex.Message}");
        }
    }

    private async void OnPreviewTapped(object sender, TappedEventArgs e)
    {
        await ImagePreviewOverlay.FadeTo(0, 200, Easing.CubicInOut);
        ImagePreviewOverlay.IsVisible = false;
        PreviewImage.Source = null;
    }
}
