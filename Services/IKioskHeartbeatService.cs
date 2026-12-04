namespace PunchKioskMobile.Services;

public interface IKioskHeartbeatService
{
    event EventHandler<bool>? ConnectionChanged;

    bool IsServerConnected { get; }
    string LastError { get; }
    string CurrentPage { get; }

    void Start();
    void SetCurrentPage(string currentPage);
    void SetLastError(string? error);
    Task SendNowAsync(string? currentPage = null, CancellationToken cancellationToken = default);
}
