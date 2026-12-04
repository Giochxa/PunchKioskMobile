using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Maui.Camera;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
#if ANDROID
using Android.Hardware.Camera2;
#endif
using Microsoft.Maui.Devices;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Layouts;
using PunchKioskMobile.Services;
using PunchKioskMobile.ViewModels;
using PunchKioskMobile.Config;
using PunchKioskMobile.Models;
using static Microsoft.Maui.Controls.ImageSource;


using CommunityToolkit.Mvvm.Messaging;

namespace PunchKioskMobile.Views.Pages
{
    public partial class PunchPage : ContentPage
    {
        private readonly PunchViewModel _vm;
        private readonly ICameraService _cameraService;
        private readonly ICameraProvider _cameraProvider;
        private readonly IApiService _apiService;
        private readonly IKioskHeartbeatService _heartbeat;
        private readonly HttpClient _idleImageHttpClient = new();

        private CameraView? _cameraView;
#if ANDROID
        private UsbCameraPreview? _usbPreview;
        private Image? _usbPreviewImage;
        private UsbFallbackView? _usbFallbackView;
        private DirectUsbView? _directUsbView;
        private DirectUsbCamera? _directUsbCamera;
        private CancellationTokenSource? _usbMonitorCts;
        private Task _usbCameraCleanup = Task.CompletedTask;
#endif
        private CancellationTokenSource? _cameraCts;
        private readonly SemaphoreSlim _cameraStartLock = new(1, 1);
        private CancellationToken _scheduledCameraToken;
        private bool _isPageVisible;
        private CancellationTokenSource? _clockCts;
        private CancellationTokenSource? _blinkCts;
        private CancellationTokenSource? _balloonCts;
        private CancellationTokenSource? _idleCts;
        private CancellationTokenSource? _successNoteFlashCts;

        private double _lastWidth = 0;
        private double _lastHeight = 0;
        private DateTime _lastActivityAt = DateTime.UtcNow;
        private DateTime _lastKioskSettingsFetchAt = DateTime.MinValue;
        private bool _isIdleNoteVisible;
        private KioskSettings? _cachedKioskSettings;
        private bool _isSubscribedToIdleNoteUpdates;
        private bool _isSubscribedToSyncSettingsUpdates;
        private bool _isRefreshingIdleNote;
        private double _idleNoteBaseFontSize = KioskSettings.DefaultIdleNoteFontSize;
        private double _idleSubTextBaseFontSize = KioskSettings.DefaultIdleSubTextFontSize;

        public PunchPage(PunchViewModel viewModel, ICameraService cameraService, ICameraProvider cameraProvider, IApiService apiService, IKioskHeartbeatService heartbeat)
        {
            InitializeComponent();
#if ANDROID
            CameraPreviewHost.SizeChanged += (_, _) => LayoutUsbFallback();
#endif
#if ANDROID
            if (!OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                StartupOverlay.IsVisible = true;
                Loaded += PlayStartupAnimation;
            }
#endif
            BindingContext = _vm = viewModel;
            _cameraService = cameraService;
            _cameraProvider = cameraProvider;
            _apiService = apiService;
            _heartbeat = heartbeat;
            ClockLabel.Text = DateTime.Now.ToString("dd/MM/yyyy, HH:mm:ss");
            foreach (var button in KeypadGrid.Children.OfType<Button>())
            {
                button.WidthRequest = -1;
                button.HeightRequest = -1;
                button.MinimumWidthRequest = 0;
                button.MinimumHeightRequest = 0;
                button.HorizontalOptions = LayoutOptions.Fill;
                button.VerticalOptions = LayoutOptions.Fill;
            }

            Loaded += (_, __) =>
            {
                EmployeeIdEntry?.Focus();
                if (_isPageVisible && _cameraCts is not null)
                    _ = StartPunchCameraAsync(_cameraCts.Token);
            };
        }

#if ANDROID
        private async void PlayStartupAnimation(object? sender, EventArgs e)
        {
            Loaded -= PlayStartupAnimation;
            try
            {
                // Match the supplied SVG's five-second rotation rate.
                await StartupLogo.RotateTo(90, 1250, Easing.Linear);
            }
            finally
            {
                StartupOverlay.IsVisible = false;
            }
        }
#endif

        // ----------------- NUMERIC KEYPAD -----------------
        private void Digit_Clicked(object sender, EventArgs e)
        {
            RegisterActivity();
            if (sender is Button btn)
                _vm.NumberCommand.Execute(btn.Text);

            EmployeeIdEntry.Text = _vm.EnteredId;
            EmployeeIdEntry.Focus();
        }

        private void Clear_Clicked(object sender, EventArgs e)
        {
            RegisterActivity();
            _vm.ClearCommand.Execute(null);
            EmployeeIdEntry.Text = _vm.EnteredId;
            EmployeeIdEntry.Focus();
        }

        private void Backspace_Clicked(object sender, EventArgs e)
        {
            RegisterActivity();
            _vm.BackspaceCommand.Execute(null);
            EmployeeIdEntry.Text = _vm.EnteredId;
            EmployeeIdEntry.Focus();
        }

        private void Entry_Focused(object sender, FocusEventArgs e) { }
        private void Entry_Unfocused(object sender, FocusEventArgs e) => EmployeeIdEntry?.Focus();
        private void Entry_Completed(object sender, EventArgs e) => SubmitPunch();
        private void Submit_Clicked(object sender, EventArgs e) => SubmitPunch();
        private void Activity_Tapped(object sender, TappedEventArgs e) => RegisterActivity();

        // ----------------- SUBMIT -----------------
        private async void SubmitPunch()
        {
            RegisterActivity();
            _vm.PhotoPath = null;
            await _vm.SubmitPunchAsync();
            

            bool success = _vm.ResultMessage.StartsWith("Punch saved", StringComparison.OrdinalIgnoreCase);

            if (success)
            {

                ShowResult(_vm.PhotoPath, $"წარმატებით დაფიქსირდა – {_vm.EmployeeInitials}", Colors.LimeGreen);
                if (!string.IsNullOrWhiteSpace(_vm.SuccessKioskNote))
                    await SoundService.PlayNoteAsync();
                else if (_vm.IsBirthdayPunch)
                    await SoundService.PlayBirthdayAsync();
                else
                    await SoundService.PlaySuccessAsync();
            }
            else
            {
                await SoundService.PlayErrorAsync();
                ShowResult("incorrectid.png", _vm.ResultMessage, Colors.Red);
            }

            ClockLabel1.Text = DateTime.Now.ToString("dd/MM/yyyy, HH:mm:ss");

            await Task.Delay(_vm.HasSuccessNotes ? 4000 : 2500);
            //if (!string.IsNullOrWhiteSpace(_vm.PhotoPath))
            //{
            //    ResultImage.Source = ImageSource.FromFile(_vm.PhotoPath);
            //    ResultImage.IsVisible = true;
            //}
            HideResult();
            
        }

        // ----------------- OVERLAY -----------------
        private void ShowResult(string? photoPath, string message, Color color)
        {
            _heartbeat.SetCurrentPage(color == Colors.LimeGreen ? "PunchSuccess" : "PunchError");
            ResultOverlay.IsVisible = true;
            ResultOverlay.Opacity = 1;

            if (!string.IsNullOrEmpty(photoPath))
            {
                // ✔ If it's a real file → show it
                if (File.Exists(photoPath))
                {
                    ResultImage.Source = ImageSource.FromFile(photoPath);
                }
                else
                {
                    // ✔ If it's NOT a file → treat as embedded resource (incorrectid.png)
                    ResultImage.Source = photoPath;
                }
            }
            else
            {
                ResultImage.Source = null;
            }

            ResultLabel.Text = message;
            ResultLabel.TextColor = color;

            SuccessNotesBorder.IsVisible = _vm.HasSuccessNotes;
            SuccessNotesPanel.IsVisible = _vm.HasSuccessNotes;
            BirthdayNoteLabel.IsVisible = !string.IsNullOrWhiteSpace(_vm.SuccessBirthdayNote);
            KioskNoteLabel.IsVisible = !string.IsNullOrWhiteSpace(_vm.SuccessKioskNote);

            if (_vm.HasSuccessNotes)
                StartSuccessNoteFlash();
            else
                StopSuccessNoteFlash();

            if (_vm.IsBirthdayPunch)
                StartBalloonAnimation();
            else
                StopBalloonAnimation();
        }




        private void HideResult()
        {
            StopBalloonAnimation();
            StopSuccessNoteFlash();
            ResultOverlay.IsVisible = false;
            EmployeeIdEntry.Text = string.Empty;
            EmployeeIdEntry.Focus();
            _heartbeat.SetCurrentPage("Punch");
            RegisterActivity();
        }

        private void RegisterActivity()
        {
            _lastActivityAt = DateTime.UtcNow;

            if (_isIdleNoteVisible)
                HideIdleNote();
        }

        private void IdleNoteOverlay_Tapped(object sender, TappedEventArgs e) => RegisterActivity();
        private void IdleNoteCloseButton_Clicked(object sender, EventArgs e) => RegisterActivity();

        private void StartIdleMonitor(bool resetActivity = true)
        {
            _idleCts?.Cancel();
            if (resetActivity)
                _lastActivityAt = DateTime.UtcNow;

            _idleCts = new CancellationTokenSource();
            _ = RunIdleMonitorAsync(_idleCts.Token);
        }

        private async Task RunIdleMonitorAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (ResultOverlay.IsVisible)
                    {
                        await Task.Delay(250, token);
                        continue;
                    }

                    if (_isIdleNoteVisible)
                    {
                        if (ShouldRefreshKioskSettings())
                            await RefreshVisibleIdleNoteAsync(token);

                        await Task.Delay(1000, token);
                        continue;
                    }

                    var remaining = GetIdleNoteDelay() - (DateTime.UtcNow - _lastActivityAt);
                    if (remaining > TimeSpan.Zero)
                    {
                        var delay = remaining > TimeSpan.FromSeconds(1)
                            ? remaining
                            : TimeSpan.FromMilliseconds(100);
                        await Task.Delay(delay, token);
                        continue;
                    }

                    if (DateTime.UtcNow - _lastActivityAt >= GetIdleNoteDelay())
                        await ShowIdleNoteAsync(token);

                    // Cached/missing settings may complete synchronously. Always
                    // yield so a disabled idle note cannot starve the UI thread.
                    await Task.Delay(1000, token);
                }
            }
            catch (TaskCanceledException) { }
        }

        private async Task RefreshVisibleIdleNoteAsync(CancellationToken token)
        {
            if (_isRefreshingIdleNote)
                return;

            _isRefreshingIdleNote = true;
            try
            {
                await ShowIdleNoteAsync(token);
            }
            finally
            {
                _isRefreshingIdleNote = false;
            }
        }

        private async Task ShowIdleNoteAsync(CancellationToken token)
        {
            try
            {
                var settings = await GetKioskSettingsForIdleDisplayAsync(token);
                if (token.IsCancellationRequested || settings == null)
                    return;

                var note = settings.IdleNote?.Trim();
                var subText = string.IsNullOrWhiteSpace(settings.IdleSubText)
                    ? "დასაფიქსირებლად შეეხეთ ეკრანს"
                    : settings.IdleSubText.Trim();
                var backgroundColor = TryParseColor(settings.BackgroundColor, Color.FromArgb("#1E1E1E"));
                var textColor = TryParseColor(settings.TextColor, Colors.White);
                var subTextColor = TryParseColor(settings.SubTextColor, Color.FromArgb("#DDDDDD"));
                var noteFontFamily = ResolveFontFamily(settings.IdleNoteFontFamily);
                var noteFontAttributes = ParseFontAttributes(settings.IdleNoteFontAttributes ?? settings.IdleNoteTextStyle, FontAttributes.Bold | FontAttributes.Italic);
                var noteFontSize = NormalizeFontSize(settings.IdleNoteFontSize, KioskSettings.DefaultIdleNoteFontSize);
                var subTextFontFamily = ResolveFontFamily(settings.IdleSubTextFontFamily);
                var subTextFontAttributes = ParseFontAttributes(settings.IdleSubTextFontAttributes ?? settings.IdleSubTextTextStyle, FontAttributes.None);
                var subTextFontSize = NormalizeFontSize(settings.IdleSubTextFontSize, KioskSettings.DefaultIdleSubTextFontSize);

                Console.WriteLine($"[IdleNote] Settings note={(!string.IsNullOrWhiteSpace(note))}, image={DescribeIdleImageValue(settings.IdleNoteImageUrl)}");
                if (string.IsNullOrWhiteSpace(note) && string.IsNullOrWhiteSpace(settings.IdleNoteImageUrl))
                {
                    if (_isIdleNoteVisible)
                        await MainThread.InvokeOnMainThreadAsync(HideIdleNote);

                    _lastActivityAt = DateTime.UtcNow;
                    return;
                }

                var (imageSource, isDefaultImage) = await TryCreateIdleImageSourceAsync(settings.IdleNoteImageUrl, token);

                if (string.IsNullOrWhiteSpace(note) && imageSource == null)
                {
                    _lastActivityAt = DateTime.UtcNow;
                    return;
                }

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    IdleNoteOverlay.BackgroundColor = backgroundColor;
                    IdleNoteLabel.Text = note ?? string.Empty;
                    IdleNoteLabel.TextColor = textColor;
                    IdleNoteLabel.FontFamily = noteFontFamily;
                    IdleNoteLabel.FontAttributes = noteFontAttributes;
                    IdleNoteLabel.IsVisible = !string.IsNullOrWhiteSpace(note);
                    IdleSubTextLabel.Text = subText;
                    IdleSubTextLabel.TextColor = subTextColor;
                    IdleSubTextLabel.FontFamily = subTextFontFamily;
                    IdleSubTextLabel.FontAttributes = subTextFontAttributes;
                    IdleSubTextLabel.FontSize = subTextFontSize;
                    IdleSubTextLabel.IsVisible = !string.IsNullOrWhiteSpace(subText);
                    _idleNoteBaseFontSize = noteFontSize;
                    _idleSubTextBaseFontSize = subTextFontSize;
                    ApplyIdleNoteFontScaling();

                    if (imageSource != null)
                    {
                        IdleNoteImage.Source = null;
                        IdleNoteImage.Source = imageSource;
                        IdleNoteImage.IsAnimationPlaying = true;
                        IdleNoteImageFrame.IsVisible = true;
                        IdleNoteImageFrame.BackgroundColor = isDefaultImage ? Colors.White : Colors.Transparent;
                        IdleNoteImageFrame.Padding = isDefaultImage ? new Thickness(28) : new Thickness(0);
                    }
                    else
                    {
                        IdleNoteImage.Source = null;
                        IdleNoteImageFrame.IsVisible = false;
                        IdleNoteImageFrame.BackgroundColor = Colors.Transparent;
                        IdleNoteImageFrame.Padding = new Thickness(0);
                    }

                    IdleNoteOverlay.IsVisible = true;
                    _isIdleNoteVisible = true;
                    _heartbeat.SetCurrentPage("Idle");
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[IdleNote] {ex.Message}");
                _lastActivityAt = DateTime.UtcNow;
            }
        }

        private TimeSpan GetIdleNoteDelay()
        {
            var minutes = AppSettings.IdleNoteInactivityMinutes <= 0
                ? 5
                : AppSettings.IdleNoteInactivityMinutes;

            return TimeSpan.FromMinutes(minutes);
        }

        private TimeSpan GetKioskSettingsUpdateInterval() =>
            AppSettings.SyncInterval <= TimeSpan.Zero
                ? TimeSpan.FromMinutes(5)
                : AppSettings.SyncInterval;

        private bool ShouldRefreshKioskSettings() =>
            _lastKioskSettingsFetchAt == DateTime.MinValue ||
            DateTime.UtcNow - _lastKioskSettingsFetchAt >= GetKioskSettingsUpdateInterval();

        private async Task<KioskSettings?> GetKioskSettingsForIdleDisplayAsync(CancellationToken token)
        {
            var now = DateTime.UtcNow;
            var updateInterval = GetKioskSettingsUpdateInterval();

            if (_lastKioskSettingsFetchAt != DateTime.MinValue && now - _lastKioskSettingsFetchAt < updateInterval)
                return _cachedKioskSettings;

            var settings = await _apiService.GetKioskSettingsAsync();
            if (token.IsCancellationRequested)
                return _cachedKioskSettings;

            if (settings == null)
            {
                settings = _cachedKioskSettings ?? await KioskSettingsLocalStore.LoadAsync();
            }
            else
            {
                await KioskSettingsLocalStore.SaveAsync(settings);
            }

            _cachedKioskSettings = settings;
            _lastKioskSettingsFetchAt = now;
            return _cachedKioskSettings;
        }

        private void HideIdleNote()
        {
            IdleNoteOverlay.IsVisible = false;
            _isIdleNoteVisible = false;
            _heartbeat.SetCurrentPage("Punch");
            EmployeeIdEntry.Focus();
        }

        private void ApplyKioskIdleNoteSettings(KioskSettings settings)
        {
            _cachedKioskSettings = settings;
            _lastKioskSettingsFetchAt = DateTime.UtcNow;

            if (_isIdleNoteVisible)
                _ = ShowIdleNoteAsync(_idleCts?.Token ?? CancellationToken.None);
        }

        private async Task PrimeKioskSettingsCacheAsync()
        {
            _cachedKioskSettings = null;
            _lastKioskSettingsFetchAt = DateTime.MinValue;

            var localSettings = await KioskSettingsLocalStore.LoadAsync();
            if (localSettings == null)
                return;

            _cachedKioskSettings = localSettings;
            _lastKioskSettingsFetchAt = DateTime.UtcNow;
        }

        private static Color TryParseColor(string? value, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            try
            {
                return Color.FromArgb(value.Trim());
            }
            catch
            {
                return fallback;
            }
        }

        private static string? ResolveFontFamily(string? value)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                value.Trim().Equals("Default", StringComparison.OrdinalIgnoreCase))
                return null;

            return value.Trim();
        }

        private static double NormalizeFontSize(double? value, double fallback) =>
            value.HasValue && value.Value > 0 ? Math.Clamp(value.Value, 8, 96) : fallback;

        private static FontAttributes ParseFontAttributes(string? value, FontAttributes fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            var attributes = FontAttributes.None;
            var hasValue = false;
            foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (part.Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    hasValue = true;
                    continue;
                }

                if (part.Equals("Bold", StringComparison.OrdinalIgnoreCase))
                {
                    attributes |= FontAttributes.Bold;
                    hasValue = true;
                    continue;
                }

                if (part.Equals("Italic", StringComparison.OrdinalIgnoreCase))
                {
                    attributes |= FontAttributes.Italic;
                    hasValue = true;
                }
            }

            return hasValue ? attributes : fallback;
        }

        private static string DescribeIdleImageValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "empty";

            var trimmed = value.Trim();
            if (trimmed.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                return $"base64 data image ({trimmed.Length} chars)";

            return trimmed.Length <= 120
                ? trimmed
                : $"{trimmed[..120]}... ({trimmed.Length} chars)";
        }

        private async Task<(ImageSource? Source, bool IsDefault)> TryCreateIdleImageSourceAsync(string? imageValue, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(imageValue))
                return (await TryCreatePackageImageSourceAsync("notification.png", token), true);

            var trimmed = imageValue.Trim();

            try
            {
                var bytes = TryReadBase64Image(trimmed);
                string extension;
                string cacheKey = trimmed;

                if (bytes != null)
                {
                    extension = GetImageExtension(trimmed, null);
                }
                else
                {
                    var resolvedUrl = ResolveIdleImageUrl(trimmed);
                    if (string.IsNullOrWhiteSpace(resolvedUrl))
                        return (await TryCreatePackageImageSourceAsync("notification.png", token), true);

                    Console.WriteLine($"[IdleNote] Loading image: {resolvedUrl}");
                    using var response = await _idleImageHttpClient.GetAsync(resolvedUrl, token);
                    if (!response.IsSuccessStatusCode)
                    {
                        Console.WriteLine($"[IdleNote] Image request failed: {(int)response.StatusCode} {resolvedUrl}");
                        return (await TryCreatePackageImageSourceAsync("notification.png", token), true);
                    }

                    bytes = await response.Content.ReadAsByteArrayAsync(token);
                    extension = GetImageExtension(trimmed, response.Content.Headers.ContentType?.MediaType);
                    cacheKey = resolvedUrl;
                    Console.WriteLine($"[IdleNote] Image downloaded: {bytes.Length} bytes, {response.Content.Headers.ContentType?.MediaType}");
                }

                if (bytes.Length == 0)
                    return (await TryCreatePackageImageSourceAsync("notification.png", token), true);

                if (!IsGifImage(extension, bytes))
                    bytes = ConvertIdleImageForDisplay(bytes, ref extension);

                if (bytes.Length == 0)
                    return (await TryCreatePackageImageSourceAsync("notification.png", token), true);

                var cachedPath = await SaveIdleImageToCacheAsync(bytes, cacheKey, extension, token);
                return string.IsNullOrWhiteSpace(cachedPath)
                    ? (await TryCreatePackageImageSourceAsync("notification.png", token), true)
                    : (ImageSource.FromFile(cachedPath), false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[IdleNote] Image load failed: {ex.Message}");
                return (await TryCreatePackageImageSourceAsync("notification.png", token), true);
            }
        }

        private static async Task<string?> SaveIdleImageToCacheAsync(byte[] bytes, string cacheKey, string extension, CancellationToken token)
        {
            try
            {
                if (bytes.Length == 0)
                    return null;

                extension = NormalizeImageExtension(extension);
                var fileName = GetIdleImageCacheFileName(cacheKey, extension, bytes);
                var path = Path.Combine(FileSystem.AppDataDirectory, fileName);

                await File.WriteAllBytesAsync(path, bytes, token);
                Console.WriteLine($"[IdleNote] Image cached: {path}");
                return path;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[IdleNote] Image cache failed: {ex.Message}");
                return null;
            }
        }

        private static string GetIdleImageCacheFileName(string cacheKey, string extension, byte[] bytes)
        {
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()[..12];

            try
            {
                if (Uri.TryCreate(cacheKey, UriKind.Absolute, out var uri))
                {
                    var fromUrl = Path.GetFileName(uri.LocalPath);
                    if (!string.IsNullOrWhiteSpace(fromUrl))
                        return $"idle_note_{Path.GetFileNameWithoutExtension(fromUrl)}_{hash}{NormalizeImageExtension(Path.GetExtension(fromUrl))}";
                }
            }
            catch { }

            return $"idle_note_image_{hash}{NormalizeImageExtension(extension)}";
        }

        private static async Task<ImageSource?> TryCreatePackageImageSourceAsync(string fileName, CancellationToken token)
        {
            try
            {
                await using var stream = await FileSystem.OpenAppPackageFileAsync(fileName);
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory, token);
                var bytes = memory.ToArray();

                return bytes.Length == 0
                    ? null
                    : ImageSource.FromStream(() => new MemoryStream(bytes));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[IdleNote] Package image load failed: {ex.Message}");
                return null;
            }
        }

        private static byte[] ConvertIdleImageForDisplay(byte[] bytes, ref string extension)
        {
#if ANDROID
            try
            {
                var options = new Android.Graphics.BitmapFactory.Options
                {
                    InJustDecodeBounds = true
                };
                Android.Graphics.BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, options);

                var sampleSize = CalculateAndroidImageSampleSize(options.OutWidth, options.OutHeight, 1200);
                options = new Android.Graphics.BitmapFactory.Options
                {
                    InSampleSize = sampleSize,
                    InPreferredConfig = Android.Graphics.Bitmap.Config.Argb8888
                };

                using var bitmap = Android.Graphics.BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, options);
                if (bitmap == null)
                {
                    Console.WriteLine("[IdleNote] Android image decode returned null.");
                    return Array.Empty<byte>();
                }

                using var stream = new MemoryStream();
                bitmap.Compress(Android.Graphics.Bitmap.CompressFormat.Png!, 100, stream);
                extension = ".png";
                Console.WriteLine($"[IdleNote] Image prepared for display: {bitmap.Width}x{bitmap.Height}, {stream.Length} bytes");
                return stream.ToArray();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[IdleNote] Android image conversion failed: {ex.Message}");
                return Array.Empty<byte>();
            }
#else
            return bytes;
#endif
        }

#if ANDROID
        private static int CalculateAndroidImageSampleSize(int width, int height, int maxDimension)
        {
            if (width <= 0 || height <= 0 || maxDimension <= 0)
                return 1;

            var largest = Math.Max(width, height);
            var sampleSize = 1;

            while (largest / (sampleSize * 2) >= maxDimension)
                sampleSize *= 2;

            return Math.Max(1, sampleSize);
        }
#endif

        private static byte[]? TryReadBase64Image(string value)
        {
            var commaIndex = value.IndexOf(',');
            var isDataImage = value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) && commaIndex >= 0;
            var base64 = isDataImage ? value[(commaIndex + 1)..] : value;

            if (!isDataImage && (Uri.TryCreate(value, UriKind.Absolute, out _) || value.StartsWith("/", StringComparison.Ordinal)))
                return null;

            try
            {
                return Convert.FromBase64String(base64);
            }
            catch
            {
                return null;
            }
        }

        private static string? ResolveIdleImageUrl(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return null;

            var trimmed = imageUrl.Trim();
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absolute))
                return absolute.ToString();

            if (!AppSettings.TryNormalizeServerUrl(AppSettings.ServerBaseUrl, out var baseUrl))
                return null;

            return trimmed.StartsWith("/", StringComparison.Ordinal)
                ? $"{baseUrl}{trimmed}"
                : $"{baseUrl}/{trimmed}";
        }

        private static string GetImageExtension(string imageValue, string? mediaType)
        {
            if (imageValue.StartsWith("data:image/jpeg", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mediaType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
                return ".jpg";

            if (imageValue.StartsWith("data:image/webp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mediaType, "image/webp", StringComparison.OrdinalIgnoreCase))
                return ".webp";

            if (imageValue.StartsWith("data:image/gif", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mediaType, "image/gif", StringComparison.OrdinalIgnoreCase))
                return ".gif";

            var path = imageValue.Split('?', '#')[0];
            var ext = Path.GetExtension(path);
            return NormalizeImageExtension(string.IsNullOrWhiteSpace(ext) ? ".png" : ext);
        }

        private static string NormalizeImageExtension(string extension)
        {
            if (string.IsNullOrWhiteSpace(extension))
                return ".png";

            extension = extension.StartsWith(".", StringComparison.Ordinal) ? extension : $".{extension}";
            extension = extension.ToLowerInvariant();

            return extension is ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif"
                ? extension
                : ".png";
        }

        private static bool IsGifImage(string extension, byte[] bytes)
        {
            if (string.Equals(NormalizeImageExtension(extension), ".gif", StringComparison.OrdinalIgnoreCase))
                return true;

            return bytes.Length >= 6 &&
                   bytes[0] == 'G' &&
                   bytes[1] == 'I' &&
                   bytes[2] == 'F' &&
                   bytes[3] == '8' &&
                   (bytes[4] == '7' || bytes[4] == '9') &&
                   bytes[5] == 'a';
        }

        private void StartBalloonAnimation()
        {
            StopBalloonAnimation();

            BalloonsLayer.IsVisible = true;
            _balloonCts = new CancellationTokenSource();
            RunBalloonAnimation(_balloonCts.Token);
        }

        private void StopBalloonAnimation()
        {
            _balloonCts?.Cancel();
            _balloonCts = null;

            BalloonsLayer.IsVisible = false;

            foreach (var balloon in GetBalloons())
            {
                balloon.AbortAnimation("TranslateTo");
                balloon.AbortAnimation("FadeTo");
                balloon.Opacity = 0;
                balloon.TranslationX = 0;
                balloon.TranslationY = 0;
                balloon.Scale = 1;
            }
        }

        private void RunBalloonAnimation(CancellationToken token)
        {
            var balloons = GetBalloons();

            for (var i = 0; i < balloons.Length; i++)
            {
                var balloon = balloons[i];
                var delay = i * 180;
                var sway = i % 2 == 0 ? 34 : -34;
                var duration = (uint)(2200 + (i * 120));

                _ = AnimateBalloonAsync(balloon, delay, sway, duration, token);
            }
        }

        private async Task AnimateBalloonAsync(View balloon, int delay, double sway, uint duration, CancellationToken token)
        {
            try
            {
                await Task.Delay(delay, token);
                if (token.IsCancellationRequested)
                    return;

                balloon.Opacity = 0;
                balloon.TranslationX = 0;
                balloon.TranslationY = Height * 0.12;
                balloon.Scale = 0.9;

                await Task.WhenAll(
                    balloon.FadeTo(1, 180, Easing.CubicOut),
                    balloon.ScaleTo(1.08, 260, Easing.CubicOut),
                    balloon.TranslateTo(sway, -(Height * 0.82), duration, Easing.SinOut)
                );

                if (!token.IsCancellationRequested)
                    await balloon.FadeTo(0, 180, Easing.CubicIn);
            }
            catch (TaskCanceledException) { }
            catch (Exception ex)
            {
                Console.WriteLine($"[Balloons] {ex.Message}");
            }
        }

        private View[] GetBalloons() =>
            new View[] { Balloon1, Balloon2, Balloon3, Balloon4, Balloon5, Balloon6 };

        private void StartSuccessNoteFlash()
        {
            StopSuccessNoteFlash();

            _successNoteFlashCts = new CancellationTokenSource();
            _ = RunSuccessNoteFlashAsync(_successNoteFlashCts.Token);
        }

        private void StopSuccessNoteFlash()
        {
            _successNoteFlashCts?.Cancel();
            _successNoteFlashCts = null;

            SuccessNotesBorder.Stroke = new SolidColorBrush(Color.FromArgb("#4D96FF"));
            SuccessNotesBorder.BackgroundColor = Color.FromArgb("#DD111111");
        }

        private async Task RunSuccessNoteFlashAsync(CancellationToken token)
        {
            var colors = new[]
            {
                Color.FromArgb("#FF2D55"),
                Color.FromArgb("#34C759"),
                Color.FromArgb("#007AFF"),
                Color.FromArgb("#FFD60A"),
                Color.FromArgb("#BF5AF2")
            };

            var index = 0;

            try
            {
                while (!token.IsCancellationRequested && SuccessNotesBorder.IsVisible)
                {
                    var color = colors[index % colors.Length];
                    index++;

                    await MainThread.InvokeOnMainThreadAsync(() =>
                    {
                        SuccessNotesBorder.Stroke = new SolidColorBrush(color);
                        SuccessNotesBorder.BackgroundColor = color.WithAlpha(0.18f);
                    });

                    await Task.Delay(180, token);
                }
            }
            catch (TaskCanceledException) { }
        }

        //Animated intro logo display
        //private async Task RunIntroAnimationAsync()
        //{
        //    try
        //    {
        //        IntroLogo.IsVisible = true;
        //        IntroLogo.Opacity = 0;
        //        IntroLogo.Scale = 0.92;

        //        await Task.WhenAll(
        //            IntroLogo.FadeTo(1, 250, Easing.CubicOut),
        //            IntroLogo.ScaleTo(1.0, 250, Easing.CubicOut)
        //        );

        //        await Task.Delay(100);

        //        await Task.WhenAll(
        //            IntroLogo.ScaleTo(1.06, 300, Easing.CubicInOut),
        //            IntroLogo.FadeTo(0, 250, Easing.CubicOut)
        //        );

        //        IntroLogo.IsVisible = false;
        //    }
        //    catch (Exception ex)
        //    {
        //        Console.WriteLine($"[Intro Animation] {ex.Message}");
        //    }
        //}

        // ----------------- CAMERA + CLOCK -----------------
protected override async void OnAppearing()
{
    base.OnAppearing();
    _isPageVisible = true;
    _heartbeat.SetCurrentPage("Punch");

    // Render the clock before camera initialization or local-settings I/O.
    ClockLabel.Text = DateTime.Now.ToString("dd/MM/yyyy, HH:mm:ss");
    _clockCts?.Cancel();
    _clockCts = new CancellationTokenSource();
    _ = RunClockAsync(_clockCts.Token);
    _blinkCts?.Cancel();
    _blinkCts = new CancellationTokenSource();
    _ = BlinkWhenOfflineAsync(_blinkCts.Token);
    _cameraCts?.Cancel();
    _cameraCts = new CancellationTokenSource();
#if ANDROID
    _usbMonitorCts?.Cancel();
    _usbMonitorCts = new CancellationTokenSource();
    CameraOfflineOverlay.IsVisible = AppSettings.PunchCamera == "External";
    _ = MonitorUsbCameraAsync(_usbMonitorCts.Token);
#endif
    if (IsLoaded)
        _ = StartPunchCameraAsync(_cameraCts.Token);

    if (Shell.Current is AppShell appShell && !appShell.IsPrompting)
        appShell.ResetFlyoutLock();

    var appearanceToken = _clockCts.Token;
    await PrimeKioskSettingsCacheAsync();
    if (!_isPageVisible || appearanceToken.IsCancellationRequested)
        return;

    if (!_isSubscribedToIdleNoteUpdates)
    {
        WeakReferenceMessenger.Default.Register<PunchPage, KioskIdleNoteSettingsChangedMessage>(
            this, static (recipient, message) => recipient.ApplyKioskIdleNoteSettings(message.Settings));
        _isSubscribedToIdleNoteUpdates = true;
    }

    if (!_isSubscribedToSyncSettingsUpdates)
    {
        WeakReferenceMessenger.Default.Register<PunchPage, ServerSettingsChangedMessage>(this, static (recipient, _) =>
        {
            if (recipient._isIdleNoteVisible)
                recipient.HideIdleNote();

            recipient.StartIdleMonitor(resetActivity: false);
        });
        _isSubscribedToSyncSettingsUpdates = true;
    }


    StartIdleMonitor();

    // 🟢 Subscribe for background photo update (instant overlay refresh)
    WeakReferenceMessenger.Default.Register<PunchPage, PhotoCapturedMessage>(this,
        static async (recipient, message) =>
        {
            var path = message.Path;
            try
            {
                if (recipient.ResultOverlay.IsVisible && !string.IsNullOrWhiteSpace(path))
                {
                    await MainThread.InvokeOnMainThreadAsync(() =>
                    {
                        recipient.ResultImage.Source = ImageSource.FromFile(path);
                    });
                    await recipient.ResultImage.FadeTo(1, 200); // smooth transition
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PhotoCaptured handler] {ex.Message}");
            }
        });
}

        private async Task StartPunchCameraAsync(CancellationToken token)
        {
            if (token.IsCancellationRequested || _scheduledCameraToken == token)
                return;
            _scheduledCameraToken = token;
            var acquired = false;
            try
            {
                await _cameraStartLock.WaitAsync(token);
                acquired = true;
                if (!_isPageVisible || !IsLoaded || token.IsCancellationRequested)
                    return;

                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
#if WINDOWS
                    // WinUI starts preview when its handler connects.
                    if (_cameraView is not null)
                        return;
#endif
#if ANDROID
                    if (AppSettings.PunchCamera == "External" &&
                        await TryStartDirectUsbAsync(token))
                        return;
#endif

                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(15));
#if ANDROID
                    timeout.Token.ThrowIfCancellationRequested();
                    var cameraManager = Android.App.Application.Context.GetSystemService(
                        Android.Content.Context.CameraService) as CameraManager;
                    if (cameraManager is null)
                        return;

                    // A USB webcam can be enumerated without a built-in camera feature.
                    var cameraIds = cameraManager.GetCameraIdList();
                    if (cameraIds.Length == 0)
                        return;

                    if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
                        return;
#endif

                    await _cameraProvider.RefreshAvailableCameras(timeout.Token);
                    var cameras = _cameraProvider.AvailableCameras;
                    if (cameras is null || cameras.Count == 0)
                        return;

#if ANDROID
                    var connectedCameras = cameras.Where(camera => cameraIds.Contains(camera.DeviceId)).ToList();
                    var selected = AppSettings.PunchCamera switch
                    {
                        "External" => connectedCameras.FirstOrDefault(camera => IsExternalCamera(cameraManager, camera.DeviceId)),
                        "Back" => connectedCameras.FirstOrDefault(camera =>
                            camera.Position == CommunityToolkit.Maui.Core.Primitives.CameraPosition.Rear)
                            ?? connectedCameras.FirstOrDefault(),
                        _ => connectedCameras.FirstOrDefault(camera =>
                            camera.Position == CommunityToolkit.Maui.Core.Primitives.CameraPosition.Front)
                            ?? connectedCameras.FirstOrDefault()
                    };
                    if (selected is null)
                        return;

                    var isUsbCamera = AppSettings.PunchCamera == "External" || IsExternalCamera(cameraManager, selected.DeviceId);
                    if (isUsbCamera)
                    {
                        timeout.Token.ThrowIfCancellationRequested();
                        await StartUsbPreviewAsync(selected.DeviceId, timeout.Token);
                        return;
                    }
#else
                    var selected = cameras[0];
#endif

                    timeout.Token.ThrowIfCancellationRequested();
                    if (_cameraView is null)
                    {
                        // Connecting the handler starts the camera automatically.
                        var cameraView = new CameraView();
                        cameraView.SelectedCamera = selected;
                        AbsoluteLayout.SetLayoutFlags(cameraView, AbsoluteLayoutFlags.All);
                        AbsoluteLayout.SetLayoutBounds(cameraView, new Rect(0, 0, 1, 1));
                        _cameraView = cameraView;
                        CameraPreviewHost.Children.Add(cameraView);
                        _cameraService.Attach(cameraView);
                        _cameraService.MarkPreviewStarted();
                        return;
                    }

#if !WINDOWS
                    _cameraView.StopCameraPreview();
                    _cameraView.SelectedCamera = selected;
                    await _cameraView.StartCameraPreview(timeout.Token);
                    _cameraService.Attach(_cameraView);
                    _cameraService.MarkPreviewStarted();
#endif
                });
            }
            catch (OperationCanceledException)
            {
                // Leaving the page or a slow camera must not delay the home UI.
            }
            catch (Exception ex)
            {
                _heartbeat.SetLastError($"Camera start: {ex.Message}");
                Console.WriteLine($"Camera start error: {ex.Message}");
            }
            finally
            {
                if (acquired)
                    _cameraStartLock.Release();
            }
        }

#if ANDROID
        private async Task MonitorUsbCameraAsync(CancellationToken token)
        {
            string? previousDevice = null;
            var initialized = false;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        await MainThread.InvokeOnMainThreadAsync(() =>
                        {
                            if (token.IsCancellationRequested || !_isPageVisible || !IsLoaded)
                                return;
                            if (AppSettings.PunchCamera != "External")
                            {
                                initialized = false;
                                CameraOfflineOverlay.IsVisible = false;
                                return;
                            }

                            var manager = Android.App.Application.Context.GetSystemService(
                                Android.Content.Context.UsbService) as Android.Hardware.Usb.UsbManager;
                            var deviceName = manager is null ? null : DirectUsbCamera.FindDevice(manager)?.DeviceName;
                            var changed = initialized && deviceName != previousDevice;
                            var initiallyMissing = !initialized && deviceName is null;
                            initialized = true;
                            previousDevice = deviceName;
                            if (!changed && !initiallyMissing)
                                return;

                            Android.Util.Log.Info("PunchKioskUsb", deviceName is null
                                ? "USB webcam disconnected; showing offline placeholder."
                                : "USB webcam attached; restarting preview.");

                            // Invalidate pending initialization before queuing recovery.
                            // The placeholder masks the stale native surface immediately.
                            _cameraCts?.Cancel();
                            _cameraCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                            CameraOfflineOverlay.IsVisible = true;
                            _cameraService.SetExternalCapture(() => Task.FromResult<string?>(null));
                            _ = RecoverUsbCameraAsync(deviceName is not null, _cameraCts.Token);
                        });
                    }
                    catch (Exception ex) when (!token.IsCancellationRequested)
                    {
                        Android.Util.Log.Warn("PunchKioskUsb", $"USB device check: {ex.Message}");
                    }
                    await Task.Delay(500, token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("PunchKioskUsb", $"USB device monitor: {ex}");
            }
        }

        private async Task RecoverUsbCameraAsync(bool connected, CancellationToken token)
        {
            var acquired = false;
            try
            {
                await _cameraStartLock.WaitAsync(token);
                acquired = true;
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    token.ThrowIfCancellationRequested();
                    StopUsbPreview();
                    _cameraService.SetExternalCapture(() => Task.FromResult<string?>(null));
                });
                await _usbCameraCleanup.WaitAsync(token);
                _cameraStartLock.Release();
                acquired = false;
                token.ThrowIfCancellationRequested();
                if (connected && _isPageVisible)
                    await StartPunchCameraAsync(token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("PunchKioskUsb", $"USB reconnect: {ex}");
            }
            finally
            {
                if (acquired)
                    _cameraStartLock.Release();
            }
        }

        private async Task<bool> TryStartDirectUsbAsync(CancellationToken token)
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(24) || !Android.OS.Process.Is64Bit() ||
                Android.App.Application.Context.GetSystemService(Android.Content.Context.UsbService)
                    is not Android.Hardware.Usb.UsbManager manager ||
                DirectUsbCamera.FindDevice(manager) is not { } device)
                return false;

            if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
                return false;

            token.ThrowIfCancellationRequested();
            StopUsbPreview();
            await _usbCameraCleanup.WaitAsync(token);
            if (_cameraView is not null)
            {
                _cameraService.Detach(_cameraView);
                _cameraView.StopCameraPreview();
                CameraPreviewHost.Children.Remove(_cameraView);
                _cameraView.Handler?.DisconnectHandler();
                _cameraView = null;
            }

            using var startup = CancellationTokenSource.CreateLinkedTokenSource(token);
            startup.CancelAfter(TimeSpan.FromSeconds(30));
            try
            {
                var view = new DirectUsbView { Rotation = AppSettings.UsbPreviewRotationIndex * 90 };
                _directUsbView = view;
                LayoutUsbFallback();
                CameraPreviewHost.Children.Add(view);
                var texture = view.Handler?.PlatformView as Android.Views.TextureView
                    ?? throw new InvalidOperationException("Direct USB preview could not be attached.");
                var camera = new DirectUsbCamera(texture, AppSettings.UsbPreviewRotationIndex * 90, AppSettings.UsbCameraMirror);
                _directUsbCamera = camera;
                await camera.StartAsync(Android.App.Application.Context, manager, device, startup.Token);
                startup.Token.ThrowIfCancellationRequested();
                _cameraService.SetExternalCapture(camera.CaptureAsync);
                CameraOfflineOverlay.IsVisible = false;
                return true;
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                Android.Util.Log.Warn("PunchKioskUsb", $"Direct USB unavailable, trying Camera2: {ex}");
                StopUsbPreview();
                return false;
            }
        }

        private static bool IsExternalCamera(CameraManager manager, string deviceId)
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(23))
                return false;

            using var characteristics = manager.GetCameraCharacteristics(deviceId);
            using var facing = characteristics.Get(CameraCharacteristics.LensFacing) as Java.Lang.Integer;
            return facing?.IntValue() == (int)LensFacing.External;
        }

        private async Task StartUsbPreviewAsync(string deviceId, CancellationToken token)
        {
            if (_cameraView is not null)
            {
                _cameraService.Detach(_cameraView);
                _cameraView.StopCameraPreview();
                CameraPreviewHost.Children.Remove(_cameraView);
                _cameraView.Handler?.DisconnectHandler();
                _cameraView = null;
            }

            StopUsbPreview();
            await _usbCameraCleanup.WaitAsync(token);
            var image = new Image { Aspect = Aspect.AspectFit };
            AbsoluteLayout.SetLayoutFlags(image, AbsoluteLayoutFlags.All);
            AbsoluteLayout.SetLayoutBounds(image, new Rect(0, 0, 1, 1));
            CameraPreviewHost.Children.Add(image);
            _usbPreviewImage = image;
            var preview = new UsbCameraPreview(image, CreateUsbFallback, AppSettings.UsbPreviewRotationIndex * 90, AppSettings.UsbCameraMirror);
            _usbPreview = preview;
            try
            {
                await preview.StartAsync(deviceId, token);
                token.ThrowIfCancellationRequested();
                _cameraService.SetExternalCapture(preview.CaptureAsync);
                CameraOfflineOverlay.IsVisible = false;
            }
            catch
            {
                if (ReferenceEquals(_usbPreview, preview))
                    StopUsbPreview();
                throw;
            }
        }

        private AndroidX.Camera.View.PreviewView CreateUsbFallback()
        {
            var view = new UsbFallbackView { Rotation = AppSettings.UsbPreviewRotationIndex * 90 };
            _usbFallbackView = view;
            LayoutUsbFallback();
            CameraPreviewHost.Children.Add(view);
            return view.Handler?.PlatformView as AndroidX.Camera.View.PreviewView
                ?? throw new InvalidOperationException("USB preview view could not be attached.");
        }

        private void LayoutUsbFallback()
        {
            var view = (View?)_directUsbView ?? _usbFallbackView;
            if (view is null)
                return;

            var width = CameraPreviewHost.Width;
            var height = CameraPreviewHost.Height;
            // MAUI scales before rotating: use the local Y axis at quarter
            // turns so mirroring always flips the final screen horizontally.
            var quarterTurn = AppSettings.UsbPreviewRotationIndex % 2 == 1;
            view.ScaleX = AppSettings.UsbCameraMirror && !quarterTurn ? -1 : 1;
            view.ScaleY = AppSettings.UsbCameraMirror && quarterTurn ? -1 : 1;
            if (AppSettings.UsbPreviewRotationIndex % 2 == 1 && width > 0 && height > 0)
            {
                AbsoluteLayout.SetLayoutFlags(view, AbsoluteLayoutFlags.None);
                AbsoluteLayout.SetLayoutBounds(view, new Rect((width - height) / 2, (height - width) / 2, height, width));
            }
            else
            {
                AbsoluteLayout.SetLayoutFlags(view, AbsoluteLayoutFlags.All);
                AbsoluteLayout.SetLayoutBounds(view, new Rect(0, 0, 1, 1));
            }
        }

        private void StopUsbPreview()
        {
            if (_usbPreview is null && _directUsbView is null)
                return;

            _cameraService.SetExternalCapture(null);
            _usbPreview?.Dispose();
            _usbPreview = null;
            if (_directUsbCamera is { } directCamera)
                _usbCameraCleanup = Task.WhenAll(_usbCameraCleanup, directCamera.StopAsync());
            _directUsbCamera = null;
            if (_directUsbView is not null)
                CameraPreviewHost.Children.Remove(_directUsbView);
            _directUsbView = null;
            if (_usbPreviewImage is not null)
                CameraPreviewHost.Children.Remove(_usbPreviewImage);
            _usbPreviewImage = null;
            if (_usbFallbackView is not null)
                CameraPreviewHost.Children.Remove(_usbFallbackView);
            _usbFallbackView = null;
        }
#endif

        protected override void OnDisappearing()
{
    base.OnDisappearing();
    _isPageVisible = false;

    try
    {
        _clockCts?.Cancel();
        _cameraCts?.Cancel();
        _blinkCts?.Cancel();
        _balloonCts?.Cancel();
        _idleCts?.Cancel();

#if ANDROID
        _usbMonitorCts?.Cancel();
        StopUsbPreview();
#endif
#if !WINDOWS
        if (_cameraView is not null)
            _cameraService.Detach(_cameraView);
        _cameraView?.StopCameraPreview();
#endif
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Cleanup error: {ex.Message}");
    }

    // 🧹 Unsubscribe to prevent duplicate messages
    WeakReferenceMessenger.Default.Unregister<PhotoCapturedMessage>(this);
    WeakReferenceMessenger.Default.Unregister<KioskIdleNoteSettingsChangedMessage>(this);
    WeakReferenceMessenger.Default.Unregister<ServerSettingsChangedMessage>(this);
    _isSubscribedToIdleNoteUpdates = false;
    _isSubscribedToSyncSettingsUpdates = false;
}


        private async Task RunClockAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await MainThread.InvokeOnMainThreadAsync(() =>
                    {
                        ClockLabel.Text = DateTime.Now.ToString("dd/MM/yyyy, HH:mm:ss");
                    });

                    await Task.Delay(1000, token);
                }
            }
            catch (TaskCanceledException) { }
        }

        // ----------------- 🟡 BLINK WHEN OFFLINE -----------------
        private async Task BlinkWhenOfflineAsync(CancellationToken token)
        {
            try
            {
                var frame = this.FindByName<Frame>("ConnectionFrame");
                if (frame == null) return;

                while (!token.IsCancellationRequested)
                {
                    if (_vm.ConnectionStatus.Equals("Offline", StringComparison.OrdinalIgnoreCase))
                    {
                        await MainThread.InvokeOnMainThreadAsync(async () =>
                        {
                            await frame.FadeTo(0.3, 500);
                            await frame.FadeTo(1.0, 500);
                        });
                    }
                    else
                    {
                        await Task.Delay(1000, token);
                    }
                }
            }
            catch (TaskCanceledException) { }
            catch (Exception ex)
            {
                Console.WriteLine($"[BlinkWhenOfflineAsync] Error: {ex.Message}");
            }
        }

        // ----------------- ✅ RESPONSIVE SCALING -----------------
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);

            if (width <= 0 || height <= 0)
                return;

            if (Math.Abs(width - _lastWidth) < 1 && Math.Abs(height - _lastHeight) < 1)
                return;

            _lastWidth = width;
            _lastHeight = height;

            try
            {
                // MAUI measures in logical units, not the panel's physical pixels.
                // Star rows bound preview/keypad; fixed rows reserve text/action space.
                var spacious = height >= 800;
                HomeGrid.RowDefinitions[1].Height = spacious ? 48 : 40;
                HomeGrid.RowDefinitions[2].Height = spacious ? 64 : 56;
                HomeGrid.RowDefinitions[4].Height = spacious ? 72 : 60;
                EmployeeIdEntry.FontSize = spacious ? 32 : 28;
                ClockLabel.FontSize = spacious ? 26 : 22;
                SubmitButton.FontSize = spacious ? 28 : 24;

                foreach (var button in KeypadGrid.Children.OfType<Button>())
                {
                    button.FontSize = spacious ? 36 : 28;
                    button.WidthRequest = -1;
                    button.HeightRequest = -1;
                    button.MinimumWidthRequest = 0;
                    button.MinimumHeightRequest = 0;
                    button.HorizontalOptions = LayoutOptions.Fill;
                    button.VerticalOptions = LayoutOptions.Fill;
                }

                ResultImage.WidthRequest = width * 0.8;
                ResultImage.HeightRequest = height * 0.4;
                IdleNoteImageFrame.WidthRequest = width * 0.85;
                IdleNoteImageFrame.HeightRequest = height * 0.35;
                ResultLabel.FontSize = spacious ? 36 : 28;
                ClockLabel1.FontSize = spacious ? 28 : 22;
                ApplyIdleNoteFontScaling();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Scaling] Error: {ex.Message}");
            }
        }

        private void ApplyIdleNoteFontScaling()
        {
            var width = Width > 0 ? Width : DeviceDisplay.MainDisplayInfo.Width / DeviceDisplay.MainDisplayInfo.Density;
            var height = Height > 0 ? Height : DeviceDisplay.MainDisplayInfo.Height / DeviceDisplay.MainDisplayInfo.Density;
            var scale = Math.Min(width / 600.0, height / 1024.0);
            var baseSize = NormalizeFontSize(_idleNoteBaseFontSize, KioskSettings.DefaultIdleNoteFontSize);
            var minSize = Math.Min(24, baseSize);
            var maxSize = Math.Max(baseSize, 52);

            IdleNoteLabel.FontSize = Math.Clamp(baseSize * scale, minSize, maxSize);
            IdleSubTextLabel.FontSize = NormalizeFontSize(_idleSubTextBaseFontSize, KioskSettings.DefaultIdleSubTextFontSize);
            // Keep the configured bottom text on one line without overflowing.
            if (!string.IsNullOrWhiteSpace(IdleSubTextLabel.Text))
            {
                var availableWidth = Math.Max(1, width - 32);
                for (var attempt = 0; attempt < 12; attempt++)
                {
                    var measuredWidth = IdleSubTextLabel.Measure(double.PositiveInfinity, double.PositiveInfinity).Request.Width;
                    if (measuredWidth <= availableWidth || IdleSubTextLabel.FontSize <= 10)
                        break;
                    IdleSubTextLabel.FontSize = Math.Max(10, IdleSubTextLabel.FontSize - 1);
                }
            }
        }


    }
}
