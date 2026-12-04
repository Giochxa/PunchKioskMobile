using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Dispatching;
using PunchKioskMobile.Views.Shared;
using PunchKioskMobile.Config;

namespace PunchKioskMobile.Views
{
    public partial class AppShell : Shell
    {
        // Auth state
        private bool _authPassed = false;
        private bool _isPrompting = false;
        private DateTimeOffset? _lastAuthUtc;
        private CancellationTokenSource? _relockCts;
        private TimeSpan RelockGrace => TimeSpan.FromSeconds(AppSettings.FlyoutRelockSeconds);

        // Exposed so MauiProgram background loop can check it
        public bool IsPrompting => _isPrompting;

        public AppShell()
        {
            InitializeComponent();

            // 1) Intercept attempts to open the flyout (hamburger/gesture)
            PropertyChanged += OnShellPropertyChanged;

            // 2) Cancel any navigation if not authenticated
            Navigating += OnShellNavigating;

            // (optional) relock on resume after grace
            //Application.Current!.Resumed += (_, __) => ResetFlyoutLock();
        }

        private void OnShellPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(FlyoutIsPresented))
            {
                // User tried to open flyout
                ExpireFlyoutAuthIfNeeded();
                if (FlyoutIsPresented && !_authPassed && !_isPrompting)
                {
                    // Immediately close and prompt
                    FlyoutIsPresented = false;
                    _ = PromptForFlyoutPasswordAsync();
                }
            }
        }

        private void OnShellNavigating(object? sender, ShellNavigatingEventArgs e)
        {
            // If you want Punch Kiosk page always allowed, whitelist it:
            // var target = e.Target?.Location?.OriginalString ?? string.Empty;
            // bool isKiosk = target.Contains("//PunchPage", StringComparison.OrdinalIgnoreCase);

            // Block ALL navigation from flyout while not authenticated
            ExpireFlyoutAuthIfNeeded();
            if (!_authPassed && !_isPrompting)
            {
                e.Cancel();                 // hard stop
                _ = PromptForFlyoutPasswordAsync(); // then ask
            }
        }

        private async Task PromptForFlyoutPasswordAsync()
        {
            
            if (_isPrompting) return;

            _isPrompting = true;
            try
            {
                // Make sure the flyout can’t be interacted with while the modal is up
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    FlyoutIsPresented = false;
                    FlyoutBehavior = FlyoutBehavior.Disabled;
                });

                var entered = await ShowPasswordPromptAsync(
                    "Enter Password",
                    "Please enter the flyout password");

                // User canceled (null) or empty => stay locked
                if (string.IsNullOrWhiteSpace(entered))
                {
                    await DisplayAlert("Canceled", "Access was canceled.", "OK");
                    return;
                }

                // TODO: load your real password from Preferences or secure storage
                var saved = Microsoft.Maui.Storage.Preferences.Get("FlyoutPassword", "1234");

                if (entered == saved)
                {
                    _authPassed = true;
                    _lastAuthUtc = DateTimeOffset.UtcNow;
                    StartRelockTimer();

                    // Re-enable flyout and open it for the user
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        FlyoutBehavior = FlyoutBehavior.Flyout;
                        FlyoutIsPresented = true;
                    });
                }
                else
                {
                    await DisplayAlert("Invalid", "Password is incorrect", "OK");
                    _authPassed = false;
                }
            }
            finally
            {
                // Always restore default flyout behavior (but keep it closed if still locked)
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    FlyoutBehavior = FlyoutBehavior.Flyout;
                    FlyoutIsPresented = false;
                });

                _isPrompting = false;
            }
        }

        private void StartRelockTimer()
        {
            _relockCts?.Cancel();
            _relockCts?.Dispose();
            _relockCts = new CancellationTokenSource();
            var token = _relockCts.Token;
            var delay = RelockGrace <= TimeSpan.Zero ? TimeSpan.Zero : RelockGrace;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delay, token);
                    if (!token.IsCancellationRequested)
                        ResetFlyoutLock(force: true);
                }
                catch (TaskCanceledException)
                {
                }
            }, token);
        }

        private void ExpireFlyoutAuthIfNeeded()
        {
            if (!_authPassed || !_lastAuthUtc.HasValue)
                return;

            if (DateTimeOffset.UtcNow - _lastAuthUtc.Value >= RelockGrace)
                ResetFlyoutLock(force: true);
        }

        private Task<string?> ShowPasswordPromptAsync(string title, string message)
        {
            var modal = new PasswordModalPage(title, message);
            return modal.ShowAsync(); // uses PushModalAsync internally (modal blocks input behind)
        }

        public void ResetFlyoutLock() => ResetFlyoutLock(force: false);

        public void ResetFlyoutLock(bool force)
        {
            // Optional grace — don’t relock if user just unlocked
            if (!force && _lastAuthUtc.HasValue && DateTimeOffset.UtcNow - _lastAuthUtc.Value < RelockGrace)
                return;

            _relockCts?.Cancel();
            _authPassed = false;
            _lastAuthUtc = null;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                FlyoutIsPresented = false;           // close if open
                FlyoutBehavior = FlyoutBehavior.Flyout;
            });
        }
    }
}
