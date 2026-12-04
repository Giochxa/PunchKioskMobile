using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;
using PunchKioskMobile.Config;
using PunchKioskMobile.Models;
using PunchKioskMobile.Services;

using CommunityToolkit.Mvvm.Messaging;

namespace PunchKioskMobile.ViewModels
{
    public partial class KioskIdleNoteViewModel : ObservableObject
    {
        private const string DefaultBackgroundColor = "#1E1E1E";
        private const string DefaultTextColor = "#FFFFFF";
        private const string DefaultSubTextColor = "#DDDDDD";
        private const string DefaultFontFamily = "Default";
        private const string DefaultIdleNoteFontAttributes = KioskSettings.DefaultIdleNoteFontAttributes;
        private const string DefaultIdleSubTextFontAttributes = "None";
        private readonly IApiService _apiService;
        private bool _isUpdatingColorFields;

        public IReadOnlyList<string> FontAttributeOptions { get; } =
            new[] { "None", "Bold", "Italic", "Bold,Italic" };

        [ObservableProperty] private string idleNote = KioskSettings.DefaultIdleNote;
        [ObservableProperty] private string idleSubText = "დასაფიქსირებლად შეეხეთ ეკრანს";
        [ObservableProperty] private string backgroundColorHex = DefaultBackgroundColor;
        [ObservableProperty] private string textColorHex = DefaultTextColor;
        [ObservableProperty] private string subTextColorHex = DefaultSubTextColor;
        [ObservableProperty] private string idleNoteFontFamily = DefaultFontFamily;
        [ObservableProperty] private double idleNoteFontSize = KioskSettings.DefaultIdleNoteFontSize;
        [ObservableProperty] private string idleNoteFontAttributes = DefaultIdleNoteFontAttributes;
        [ObservableProperty] private string idleSubTextFontFamily = DefaultFontFamily;
        [ObservableProperty] private double idleSubTextFontSize = KioskSettings.DefaultIdleSubTextFontSize;
        [ObservableProperty] private string idleSubTextFontAttributes = DefaultIdleSubTextFontAttributes;
        [ObservableProperty] private ImageSource? imagePreview;
        [ObservableProperty] private HtmlWebViewSource? imagePreviewWebSource;
        [ObservableProperty] private string idleNoteImageUrl = string.Empty;
        [ObservableProperty] private string imageStatus = "No image selected.";
        [ObservableProperty] private string statusMessage = string.Empty;
        [ObservableProperty] private bool isBusy;

        [ObservableProperty] private Color backgroundPreviewColor = Color.FromArgb(DefaultBackgroundColor);
        [ObservableProperty] private Color textPreviewColor = Color.FromArgb(DefaultTextColor);
        [ObservableProperty] private Color subTextPreviewColor = Color.FromArgb(DefaultSubTextColor);

        [ObservableProperty] private double backgroundRed;
        [ObservableProperty] private double backgroundGreen;
        [ObservableProperty] private double backgroundBlue;
        [ObservableProperty] private double textRed;
        [ObservableProperty] private double textGreen;
        [ObservableProperty] private double textBlue;
        [ObservableProperty] private double subTextRed;
        [ObservableProperty] private double subTextGreen;
        [ObservableProperty] private double subTextBlue;

        public KioskIdleNoteViewModel(IApiService apiService)
        {
            _apiService = apiService;
            SetColorPickerFromHex("background", BackgroundColorHex);
            SetColorPickerFromHex("text", TextColorHex);
            SetColorPickerFromHex("subText", SubTextColorHex);
        }

        [RelayCommand]
        private async Task LoadAsync()
        {
            if (IsBusy) return;

            IsBusy = true;
            StatusMessage = "Loading kiosk idle note...";

            try
            {
                var settings = await _apiService.GetKioskSettingsAsync();
                if (settings != null)
                {
                    await KioskSettingsLocalStore.SaveAsync(settings);
                }
                else
                {
                    settings = await KioskSettingsLocalStore.LoadAsync();
                }

                if (settings == null)
                {
                    StatusMessage = "Kiosk settings were not returned by the server and no local settings were found.";
                    return;
                }

                IdleNote = settings.IdleNote ?? string.Empty;
                IdleSubText = string.IsNullOrWhiteSpace(settings.IdleSubText)
                    ? "დასაფიქსირებლად შეეხეთ ეკრანს"
                    : settings.IdleSubText;

                BackgroundColorHex = NormalizeHex(settings.BackgroundColor, DefaultBackgroundColor);
                TextColorHex = NormalizeHex(settings.TextColor, DefaultTextColor);
                SubTextColorHex = NormalizeHex(settings.SubTextColor, DefaultSubTextColor);
                IdleNoteFontFamily = NormalizeFontFamily(settings.IdleNoteFontFamily);
                IdleNoteFontSize = NormalizeFontSize(settings.IdleNoteFontSize, KioskSettings.DefaultIdleNoteFontSize);
                IdleNoteFontAttributes = NormalizeFontAttributes(settings.IdleNoteFontAttributes ?? settings.IdleNoteTextStyle, DefaultIdleNoteFontAttributes);
                IdleSubTextFontFamily = NormalizeFontFamily(settings.IdleSubTextFontFamily);
                IdleSubTextFontSize = NormalizeFontSize(settings.IdleSubTextFontSize, KioskSettings.DefaultIdleSubTextFontSize);
                IdleSubTextFontAttributes = NormalizeFontAttributes(settings.IdleSubTextFontAttributes ?? settings.IdleSubTextTextStyle, DefaultIdleSubTextFontAttributes);

                SetColorPickerFromHex("background", BackgroundColorHex);
                SetColorPickerFromHex("text", TextColorHex);
                SetColorPickerFromHex("subText", SubTextColorHex);

                IdleNoteImageUrl = settings.IdleNoteImageUrl ?? string.Empty;
                UpdateImagePreview(IdleNoteImageUrl);

                StatusMessage = "Kiosk idle note loaded.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Load failed: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            if (IsBusy) return;

            IsBusy = true;
            StatusMessage = "Saving kiosk idle note...";

            try
            {
                var idleNoteAttributes = NormalizeFontAttributes(IdleNoteFontAttributes, DefaultIdleNoteFontAttributes);
                var idleSubTextAttributes = NormalizeFontAttributes(IdleSubTextFontAttributes, DefaultIdleSubTextFontAttributes);
                var settings = new KioskSettings
                {
                    IdleNote = NullIfWhiteSpace(IdleNote),
                    IdleSubText = NullIfWhiteSpace(IdleSubText),
                    BackgroundColor = NormalizeHex(BackgroundColorHex, DefaultBackgroundColor),
                    TextColor = NormalizeHex(TextColorHex, DefaultTextColor),
                    SubTextColor = NormalizeHex(SubTextColorHex, DefaultSubTextColor),
                    IdleNoteFontFamily = NormalizeFontFamily(IdleNoteFontFamily),
                    IdleNoteFontSize = NormalizeFontSize(IdleNoteFontSize, KioskSettings.DefaultIdleNoteFontSize),
                    IdleNoteTextStyle = idleNoteAttributes,
                    IdleNoteFontAttributes = idleNoteAttributes,
                    IdleSubTextFontFamily = NormalizeFontFamily(IdleSubTextFontFamily),
                    IdleSubTextFontSize = NormalizeFontSize(IdleSubTextFontSize, KioskSettings.DefaultIdleSubTextFontSize),
                    IdleSubTextTextStyle = idleSubTextAttributes,
                    IdleSubTextFontAttributes = idleSubTextAttributes,
                    IdleNoteImageUrl = NullIfWhiteSpace(IdleNoteImageUrl)
                };

                var result = await _apiService.SaveKioskSettingsAsync(settings);
                if (result.Success)
                {
                    await KioskSettingsLocalStore.SaveAsync(settings);
                    WeakReferenceMessenger.Default.Send(new KioskIdleNoteSettingsChangedMessage(settings));
                    StatusMessage = "Kiosk idle note saved.";
                }
                else
                {
                    await KioskSettingsLocalStore.SaveAsync(settings);
                    WeakReferenceMessenger.Default.Send(new KioskIdleNoteSettingsChangedMessage(settings));
                    StatusMessage = $"Server save failed ({result.ErrorMessage}). Saved locally.";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Save failed: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task PickImageAsync()
        {
            try
            {
                var file = await FilePicker.PickAsync(new PickOptions
                {
                    PickerTitle = "Select kiosk idle note image",
                    FileTypes = FilePickerFileType.Images
                });

                if (file == null)
                    return;

                await using var stream = await file.OpenReadAsync();
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory);
                var bytes = memory.ToArray();
                var contentType = GetImageContentType(file.FileName, file.ContentType);

                ClearCurrentImagePreview();
                IdleNoteImageUrl = $"data:{contentType};base64,{Convert.ToBase64String(bytes)}";
                ImagePreviewWebSource = CreateImagePreviewSource(IdleNoteImageUrl);
                ImageStatus = $"{file.FileName} ({bytes.Length / 1024.0:0.#} KB)";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Image selection failed: {ex.Message}";
            }
        }

        [RelayCommand]
        private void ClearImage()
        {
            IdleNoteImageUrl = string.Empty;
            ClearCurrentImagePreview();
            ImageStatus = "No image selected.";
        }

        partial void OnBackgroundColorHexChanged(string value)
        {
            if (!_isUpdatingColorFields)
                SetColorPickerFromHex("background", value);
        }

        partial void OnTextColorHexChanged(string value)
        {
            if (!_isUpdatingColorFields)
                SetColorPickerFromHex("text", value);
        }

        partial void OnSubTextColorHexChanged(string value)
        {
            if (!_isUpdatingColorFields)
                SetColorPickerFromHex("subText", value);
        }

        partial void OnBackgroundRedChanged(double value) => UpdateHexFromSliders("background");
        partial void OnBackgroundGreenChanged(double value) => UpdateHexFromSliders("background");
        partial void OnBackgroundBlueChanged(double value) => UpdateHexFromSliders("background");
        partial void OnTextRedChanged(double value) => UpdateHexFromSliders("text");
        partial void OnTextGreenChanged(double value) => UpdateHexFromSliders("text");
        partial void OnTextBlueChanged(double value) => UpdateHexFromSliders("text");
        partial void OnSubTextRedChanged(double value) => UpdateHexFromSliders("subText");
        partial void OnSubTextGreenChanged(double value) => UpdateHexFromSliders("subText");
        partial void OnSubTextBlueChanged(double value) => UpdateHexFromSliders("subText");

        private void UpdateHexFromSliders(string target)
        {
            if (_isUpdatingColorFields) return;

            _isUpdatingColorFields = true;
            try
            {
                switch (target)
                {
                    case "background":
                        BackgroundColorHex = ToHex(BackgroundRed, BackgroundGreen, BackgroundBlue);
                        BackgroundPreviewColor = Color.FromArgb(BackgroundColorHex);
                        break;
                    case "text":
                        TextColorHex = ToHex(TextRed, TextGreen, TextBlue);
                        TextPreviewColor = Color.FromArgb(TextColorHex);
                        break;
                    case "subText":
                        SubTextColorHex = ToHex(SubTextRed, SubTextGreen, SubTextBlue);
                        SubTextPreviewColor = Color.FromArgb(SubTextColorHex);
                        break;
                }
            }
            finally
            {
                _isUpdatingColorFields = false;
            }
        }

        private void SetColorPickerFromHex(string target, string? hex)
        {
            var normalized = NormalizeHex(hex, target == "background" ? DefaultBackgroundColor : target == "text" ? DefaultTextColor : DefaultSubTextColor);
            var (r, g, b) = HexToRgb(normalized);

            _isUpdatingColorFields = true;
            try
            {
                switch (target)
                {
                    case "background":
                        BackgroundColorHex = normalized;
                        BackgroundRed = r;
                        BackgroundGreen = g;
                        BackgroundBlue = b;
                        BackgroundPreviewColor = Color.FromArgb(normalized);
                        break;
                    case "text":
                        TextColorHex = normalized;
                        TextRed = r;
                        TextGreen = g;
                        TextBlue = b;
                        TextPreviewColor = Color.FromArgb(normalized);
                        break;
                    case "subText":
                        SubTextColorHex = normalized;
                        SubTextRed = r;
                        SubTextGreen = g;
                        SubTextBlue = b;
                        SubTextPreviewColor = Color.FromArgb(normalized);
                        break;
                }
            }
            finally
            {
                _isUpdatingColorFields = false;
            }
        }

        private void UpdateImagePreview(string? value)
        {
            ClearCurrentImagePreview();

            if (string.IsNullOrWhiteSpace(value))
            {
                ImageStatus = "No image selected.";
                return;
            }

            var trimmed = value.Trim();
            if (trimmed.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            {
                var commaIndex = trimmed.IndexOf(',');
                if (commaIndex >= 0)
                {
                    var bytes = Convert.FromBase64String(trimmed[(commaIndex + 1)..]);
                    ImagePreviewWebSource = CreateImagePreviewSource(trimmed);
                    ImageStatus = $"Base64 image ({bytes.Length / 1024.0:0.#} KB)";
                    return;
                }
            }

            var url = ResolveImageUrl(trimmed);
            if (url != null)
            {
                ImagePreviewWebSource = CreateImagePreviewSource(url);
                ImageStatus = url;
            }
        }

        private void ClearCurrentImagePreview()
        {
            ImagePreview = null;
            ImagePreviewWebSource = null;
        }

        private static HtmlWebViewSource CreateImagePreviewSource(string imageSource)
        {
            var safeSource = WebUtility.HtmlEncode(imageSource);
            return new HtmlWebViewSource
            {
                Html = $$"""
                       <!doctype html>
                       <html>
                       <head>
                         <meta name="viewport" content="width=device-width, initial-scale=1" />
                         <style>
                           html, body {
                             margin: 0;
                             width: 100%;
                             height: 100%;
                             background: #111111;
                             overflow: hidden;
                           }
                           body {
                             display: flex;
                             align-items: center;
                             justify-content: center;
                           }
                           img {
                             max-width: 100%;
                             max-height: 100%;
                             object-fit: contain;
                           }
                         </style>
                       </head>
                       <body><img src="{{safeSource}}" /></body>
                       </html>
                       """
            };
        }

        private static string? ResolveImageUrl(string value)
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out var absolute))
                return absolute.ToString();

            if (!AppSettings.TryNormalizeServerUrl(AppSettings.ServerBaseUrl, out var baseUrl))
                return null;

            return value.StartsWith("/", StringComparison.Ordinal)
                ? $"{baseUrl}{value}"
                : $"{baseUrl}/{value}";
        }

        private static string? NullIfWhiteSpace(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string NormalizeFontFamily(string? value) =>
            string.IsNullOrWhiteSpace(value) ? DefaultFontFamily : value.Trim();

        private static double NormalizeFontSize(double? value, double fallback) =>
            value.HasValue && value.Value > 0 ? Math.Clamp(value.Value, 8, 96) : fallback;

        private static string NormalizeFontAttributes(string? value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            var normalized = value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
            if (normalized.Equals("Italic,Bold", StringComparison.OrdinalIgnoreCase))
                return "Bold,Italic";

            return normalized.Equals("None", StringComparison.OrdinalIgnoreCase) ||
                   normalized.Equals("Bold", StringComparison.OrdinalIgnoreCase) ||
                   normalized.Equals("Italic", StringComparison.OrdinalIgnoreCase) ||
                   normalized.Equals("Bold,Italic", StringComparison.OrdinalIgnoreCase)
                ? normalized
                : fallback;
        }

        private static string NormalizeHex(string? value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            var candidate = value.Trim();
            if (!candidate.StartsWith("#", StringComparison.Ordinal))
                candidate = $"#{candidate}";

            if (candidate.Length == 4)
            {
                candidate = $"#{candidate[1]}{candidate[1]}{candidate[2]}{candidate[2]}{candidate[3]}{candidate[3]}";
            }

            try
            {
                Color.FromArgb(candidate);
                return candidate.ToUpperInvariant();
            }
            catch
            {
                return fallback;
            }
        }

        private static (double R, double G, double B) HexToRgb(string hex)
        {
            hex = NormalizeHex(hex, DefaultBackgroundColor).TrimStart('#');
            return (
                Convert.ToInt32(hex[..2], 16),
                Convert.ToInt32(hex.Substring(2, 2), 16),
                Convert.ToInt32(hex.Substring(4, 2), 16)
            );
        }

        private static string ToHex(double r, double g, double b) =>
            $"#{ClampColor(r):X2}{ClampColor(g):X2}{ClampColor(b):X2}";

        private static int ClampColor(double value) =>
            Math.Clamp((int)Math.Round(value), 0, 255);

        private static string GetImageContentType(string fileName, string? contentType)
        {
            if (!string.IsNullOrWhiteSpace(contentType) && contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                return contentType;

            return Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => "image/png"
            };
        }
    }
}
