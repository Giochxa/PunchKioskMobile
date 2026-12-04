using System.Net.Http.Json;
using PunchKioskMobile.Config;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Services;

public sealed class KioskHeartbeatService : IKioskHeartbeatService, IDisposable
{
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);
    private const int MaxRetries = 3;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private CancellationTokenSource? _cts;
    private bool _isStarted;
    private bool _isServerConnected;
    private string _currentPage = "Startup";
    private string _lastError = string.Empty;

    public event EventHandler<bool>? ConnectionChanged;

    public bool IsServerConnected => _isServerConnected;
    public string LastError => _lastError;
    public string CurrentPage => _currentPage;

    public KioskHeartbeatService(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public void Start()
    {
        if (_isStarted)
            return;

        _isStarted = true;
        _cts = new CancellationTokenSource();
        _ = RunAsync(_cts.Token);
    }

    public void SetCurrentPage(string currentPage)
    {
        if (!string.IsNullOrWhiteSpace(currentPage))
            _currentPage = currentPage.Trim();
    }

    public void SetLastError(string? error)
    {
        _lastError = string.IsNullOrWhiteSpace(error) ? string.Empty : error.Trim();
    }

    public async Task SendNowAsync(string? currentPage = null, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(currentPage))
            SetCurrentPage(currentPage);

        if (!await _sendLock.WaitAsync(0, cancellationToken))
            return;

        try
        {
            for (var attempt = 0; attempt <= MaxRetries; attempt++)
            {
                var error = await TrySendAsync(cancellationToken);
                SetLastError(error);
                if (error is null)
                {
                    SetConnection(true);
                    return;
                }

                if (attempt < MaxRetries)
                    await Task.Delay(RetryDelay, cancellationToken);
            }

            SetConnection(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task<string?> TrySendAsync(CancellationToken cancellationToken)
    {
        try
        {
            var payload = new KioskHeartbeatRequest
            {
                DeviceId = AppSettings.KioskDeviceId,
                DeviceName = string.IsNullOrWhiteSpace(AppSettings.KioskDeviceName)
                    ? AppSettings.KioskDeviceId
                    : AppSettings.KioskDeviceName.Trim(),
                AppVersion = AppSettings.AppVersion,
                CurrentPage = _currentPage,
                LastError = _lastError
            };

            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            var url = $"{AppSettings.ServerBaseUrl.TrimEnd('/')}/api/kiosk/heartbeat";
            using var response = await client.PostAsJsonAsync(url, payload, cancellationToken);
            return response.IsSuccessStatusCode ? null : $"HTTP {response.StatusCode}";
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return ex.Message;
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        try
        {
            await SendNowAsync("Startup", token);

            while (!token.IsCancellationRequested)
            {
                await Task.Delay(HeartbeatInterval, token);
                await SendNowAsync(cancellationToken: token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
    }

    private void SetConnection(bool isConnected)
    {
        if (_isServerConnected == isConnected)
            return;

        _isServerConnected = isConnected;
        ConnectionChanged?.Invoke(this, isConnected);
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _sendLock.Dispose();
    }
}
