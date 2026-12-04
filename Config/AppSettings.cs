using System.IO;
using Microsoft.Maui.Storage;

namespace PunchKioskMobile.Config;

public static class AppSettings
{
    public const string DefaultServerBaseUrl = "http://192.168.221.85:5067";
    private static string _serverBaseUrl = DefaultServerBaseUrl;
    public static string ServerBaseUrl
    {
        get => _serverBaseUrl;
        set
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (!TryNormalizeServerUrl(value, out var normalized)) return;
            _serverBaseUrl = normalized;
            Preferences.Set(nameof(ServerBaseUrl), _serverBaseUrl); // 🔄 Save immediately
        }
    }

    public static TimeSpan SyncInterval { get; set; } = TimeSpan.FromMinutes(5);
    public static double IdleNoteInactivityMinutes { get; set; } = 5;
    public static string KioskDeviceId { get; private set; } = string.Empty;
    public static string KioskDeviceName { get; set; } = string.Empty;
    public static string PunchCamera { get; set; } = "Front";
    public static int UsbPreviewRotationIndex { get; set; }
    public static bool UsbCameraMirror { get; set; }

    // Endpoints
    public static string EmployeesEndpoint => $"{ServerBaseUrl}/api/Employees";
    public static string PunchEndpoint => $"{ServerBaseUrl}/api/punches";
    public static string KioskSettingsEndpoint => $"{ServerBaseUrl}/api/kiosk/settings";

    // Local storage
    public static string ImageFolderPath =>
        Path.Combine(FileSystem.AppDataDirectory, "punch_images");

    public static string DatabasePath =>
        Path.Combine(FileSystem.AppDataDirectory, "punchkiosk.db3");

    public static string AppVersion => "1.0.0";
    public static string AppName => "Punch Kiosk";

    private const string FlyoutPasswordKey = "FlyoutPassword";
    private const string FlyoutRelockSecondsKey = "FlyoutRelockSeconds";
    private const string IdleNoteInactivityMinutesKey = "IdleNoteInactivityMinutes";
    private const string KioskDeviceIdKey = "KioskDeviceId";
    private const string KioskDeviceNameKey = "KioskDeviceName";

    // Default values
    public static string FlyoutPassword { get; set; } = "1234";
    public static int FlyoutRelockSeconds { get; set; } = 180; // 3 minutes default

    // ✅ Load preferences on startup
    public static void Load()
    {
        if (Preferences.ContainsKey(nameof(ServerBaseUrl)))
        {
            var savedUrl = Preferences.Get(nameof(ServerBaseUrl), _serverBaseUrl);
            if (TryNormalizeServerUrl(savedUrl, out var normalized))
            {
                _serverBaseUrl = normalized;
                Preferences.Set(nameof(ServerBaseUrl), _serverBaseUrl);
            }
            else
            {
                _serverBaseUrl = DefaultServerBaseUrl;
                Preferences.Set(nameof(ServerBaseUrl), _serverBaseUrl);
            }
        }

        var savedMinutes = Preferences.Get(nameof(SyncInterval), 5.0);
        SyncInterval = TimeSpan.FromMinutes(savedMinutes);
        IdleNoteInactivityMinutes = Preferences.Get(IdleNoteInactivityMinutesKey, 5.0);

        FlyoutPassword = Preferences.Get(FlyoutPasswordKey, "1234");
        FlyoutRelockSeconds = Preferences.Get(FlyoutRelockSecondsKey, 180);
        KioskDeviceId = Preferences.Get(KioskDeviceIdKey, string.Empty);
        if (string.IsNullOrWhiteSpace(KioskDeviceId))
        {
            KioskDeviceId = $"kiosk-{Guid.NewGuid():N}";
            Preferences.Set(KioskDeviceIdKey, KioskDeviceId);
        }

        KioskDeviceName = Preferences.Get(KioskDeviceNameKey, string.Empty);
        PunchCamera = Preferences.Get(nameof(PunchCamera), "Front") switch
        {
            "Back" => "Back",
            "External" => "External",
            _ => "Front"
        };
        UsbPreviewRotationIndex = Math.Clamp(Preferences.Get(nameof(UsbPreviewRotationIndex), 0), 0, 3);
        UsbCameraMirror = Preferences.Get(nameof(UsbCameraMirror), false);
    }

    // ✅ Optional manual save method (used by ViewModel)
    public static void Save(string? serverUrl = null, double? intervalMinutes = null, double? idleNoteInactivityMinutes = null)
    {
        if (!string.IsNullOrWhiteSpace(serverUrl))
        {
            if (!TryNormalizeServerUrl(serverUrl, out var normalized))
                throw new UriFormatException("Invalid server URL.");

            _serverBaseUrl = normalized;
            Preferences.Set(nameof(ServerBaseUrl), _serverBaseUrl);
        }

        if (intervalMinutes.HasValue)
        {
            SyncInterval = TimeSpan.FromMinutes(intervalMinutes.Value);
            Preferences.Set(nameof(SyncInterval), intervalMinutes.Value);
        }

        if (idleNoteInactivityMinutes.HasValue)
        {
            IdleNoteInactivityMinutes = Math.Max(0.1, idleNoteInactivityMinutes.Value);
            Preferences.Set(IdleNoteInactivityMinutesKey, IdleNoteInactivityMinutes);
        }

        Preferences.Set(FlyoutPasswordKey, FlyoutPassword);
        Preferences.Set(FlyoutRelockSecondsKey, FlyoutRelockSeconds);
        Preferences.Set(KioskDeviceNameKey, KioskDeviceName?.Trim() ?? string.Empty);
        Preferences.Set(nameof(PunchCamera), PunchCamera);
        Preferences.Set(nameof(UsbPreviewRotationIndex), UsbPreviewRotationIndex);
        Preferences.Set(nameof(UsbCameraMirror), UsbCameraMirror);
    }

    public static bool TryNormalizeServerUrl(string? value, out string normalized)
    {
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var candidate = value.Trim().TrimEnd('/');
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;

        if (string.IsNullOrWhiteSpace(uri.Host))
            return false;

        normalized = uri.GetLeftPart(UriPartial.Authority);
        return true;
    }
}
