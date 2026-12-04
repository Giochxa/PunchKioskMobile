using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PunchKioskMobile.Config;
using Microsoft.Maui.Storage;
using System;

using CommunityToolkit.Mvvm.Messaging;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.ViewModels
{
    public partial class SyncSettingsViewModel : ObservableObject
    {
        [ObservableProperty] private string serverUrl = AppSettings.ServerBaseUrl;
        [ObservableProperty] private double syncMinutes = AppSettings.SyncInterval.TotalMinutes;
        [ObservableProperty] private double idleNoteInactivityMinutes = AppSettings.IdleNoteInactivityMinutes;
        [ObservableProperty] private string statusMessage = string.Empty;
        [ObservableProperty] private string flyoutPassword = AppSettings.FlyoutPassword;
        [ObservableProperty] private int flyoutRelockSeconds = AppSettings.FlyoutRelockSeconds;
        [ObservableProperty] private string kioskDeviceName = AppSettings.KioskDeviceName;
        public string KioskDeviceId => AppSettings.KioskDeviceId;
        public IReadOnlyList<string> CameraOptions { get; } = new[] { "Front (selfie)", "Back", "External (USB)" };
        public IReadOnlyList<string> UsbRotationOptions { get; } = new[] { "Auto", "90 clockwise", "180", "90 counterclockwise" };
        [ObservableProperty] private int usbPreviewRotationIndex = AppSettings.UsbPreviewRotationIndex;
        [ObservableProperty] private bool usbCameraMirror = AppSettings.UsbCameraMirror;
        public bool ShowUsbRotation => DeviceInfo.Platform == DevicePlatform.Android && SelectedCameraIndex == 2;
        [NotifyPropertyChangedFor(nameof(ShowUsbRotation))]
        [ObservableProperty] private int selectedCameraIndex = AppSettings.PunchCamera switch
        {
            "Back" => 1,
            "External" => 2,
            _ => 0
        };

        [RelayCommand]
        private async Task SaveAsync()
        {
            if (string.IsNullOrWhiteSpace(ServerUrl))
            {
                StatusMessage = "⚠️ Please enter a valid server URL.";
                return;
            }

            if (!AppSettings.TryNormalizeServerUrl(ServerUrl, out var normalizedServerUrl))
            {
                StatusMessage = "⚠️ Server URL is invalid. Example: http://192.168.221.85:5067";
                return;
            }

            AppSettings.FlyoutPassword = FlyoutPassword;
            AppSettings.FlyoutRelockSeconds = FlyoutRelockSeconds;
            AppSettings.KioskDeviceName = KioskDeviceName;
            AppSettings.PunchCamera = SelectedCameraIndex switch
            {
                1 => "Back",
                2 => "External",
                _ => "Front"
            };
            AppSettings.UsbPreviewRotationIndex = Math.Clamp(UsbPreviewRotationIndex, 0, 3);
            AppSettings.UsbCameraMirror = UsbCameraMirror;
            AppSettings.Save(normalizedServerUrl, SyncMinutes, IdleNoteInactivityMinutes);
            ServerUrl = AppSettings.ServerBaseUrl;
            WeakReferenceMessenger.Default.Send(new ServerSettingsChangedMessage());

            StatusMessage = $"✅ Settings saved.\nServer: {ServerUrl}\nInterval: {SyncMinutes} min\nIdle note inactivity: {IdleNoteInactivityMinutes} min";

            await Task.Delay(3000);
            StatusMessage = string.Empty;
        }

        [RelayCommand]
        private void Reset()
        {
            AppSettings.FlyoutPassword = "1234";
            AppSettings.FlyoutRelockSeconds = 180;
            AppSettings.KioskDeviceName = string.Empty;
            AppSettings.PunchCamera = "Front";
            SelectedCameraIndex = 0;
            UsbPreviewRotationIndex = AppSettings.UsbPreviewRotationIndex = 0;
            UsbCameraMirror = AppSettings.UsbCameraMirror = false;
            AppSettings.Save(AppSettings.DefaultServerBaseUrl, 5, 5);
            WeakReferenceMessenger.Default.Send(new ServerSettingsChangedMessage());
            ServerUrl = AppSettings.ServerBaseUrl;
            SyncMinutes = AppSettings.SyncInterval.TotalMinutes;
            IdleNoteInactivityMinutes = AppSettings.IdleNoteInactivityMinutes;
            FlyoutPassword = AppSettings.FlyoutPassword;
            FlyoutRelockSeconds = AppSettings.FlyoutRelockSeconds;
            KioskDeviceName = AppSettings.KioskDeviceName;
            StatusMessage = "↩️ Settings reset to defaults.";
        }
    }
}
