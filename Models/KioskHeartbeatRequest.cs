namespace PunchKioskMobile.Models;

public class KioskHeartbeatRequest
{
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string AppVersion { get; set; } = string.Empty;
    public string CurrentPage { get; set; } = string.Empty;
    public string LastError { get; set; } = string.Empty;
}
