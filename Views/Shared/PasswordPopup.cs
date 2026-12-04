using CommunityToolkit.Maui.Views;
using Microsoft.Maui.Controls;
using Microsoft.Maui.ApplicationModel;
using System.Threading.Tasks;

namespace PunchKioskMobile.Views.Shared
{
    public class PasswordModalPage : ContentPage
    {
        readonly Entry _entry;
        readonly Frame _frame;
        readonly Label _titleLabel;
        readonly Label _messageLabel;
        readonly Button _okButton;
        readonly Button _cancelButton;
        TaskCompletionSource<string?>? _tcs;

        public PasswordModalPage(string title, string message)
        {
            BackgroundColor = Color.FromArgb("#80000000"); // dim backdrop

            _entry = new Entry
            {
                IsPassword = true,
                Placeholder = "Password",
                PlaceholderColor = Color.FromArgb("#DDDDDD"),
                BackgroundColor = Color.FromArgb("#adaaaa"),
                TextColor = Colors.White,
                FontSize = 18,
               
                WidthRequest=250
            };

            _okButton = new Button
            {
                Text = "OK",
                BackgroundColor = Color.FromArgb("#DDDDDD"),
                TextColor = Colors.Black,
                WidthRequest = 100
            };

            _cancelButton = new Button
            {
                Text = "Cancel",
                BackgroundColor = Color.FromArgb("#DDDDDD"),
                TextColor = Colors.Black,
                WidthRequest = 100
            };

            _titleLabel = new Label
            {
                Text = title,
                FontAttributes = FontAttributes.Bold,
                TextColor = Colors.White,
                FontSize = 22,
                HorizontalOptions = LayoutOptions.Center
            };

            _messageLabel = new Label
            {
                Text = message,
                TextColor = Colors.White,
                FontSize = 18,
                HorizontalOptions = LayoutOptions.Center
            };

            _okButton.Clicked += async (s, e) =>
            {
                _tcs?.TrySetResult(_entry.Text);
                await CloseAsync();
            };

            _cancelButton.Clicked += async (s, e) =>
            {
                _tcs?.TrySetResult(null);
                await CloseAsync();
            };

            Disappearing += (s, e) =>
            {
                if (_tcs is not null && !_tcs.Task.IsCompleted)
                    _tcs.TrySetResult(null);
            };

            _frame = new Frame
            {
                Padding = 16,
                BackgroundColor = Color.FromArgb("#1E1E1E"),
                CornerRadius = 12,
                HasShadow = true,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Content = new VerticalStackLayout
                {
                    Spacing = 12,
                    WidthRequest = 320,
                    Children =
                    {
                        _titleLabel,
                        _messageLabel,
                        _entry,
                        new HorizontalStackLayout
                        {
                            Spacing = 10,
                            HorizontalOptions = LayoutOptions.Center,
                            Children = { _okButton, _cancelButton }
                        }
                    }
                }
            };

            Content = new Grid
            {
                Children = { _frame }
            };
        }

        public async Task<string?> ShowAsync()
        {
            _tcs = new TaskCompletionSource<string?>();
            var nav = Application.Current?.MainPage?.Navigation
                      ?? throw new InvalidOperationException("Navigation not available");
            await nav.PushModalAsync(this);
            return await _tcs.Task;
        }

        private async Task CloseAsync()
        {
            var nav = Application.Current?.MainPage?.Navigation ?? Navigation;
            if (nav.ModalStack.Contains(this))
                await nav.PopModalAsync();
        }

        // 🟩 Responsive scaling logic
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);

            const double baseW = 800.0;
            const double baseH = 1280.0;
            double scaleW = width / baseW;
            double scaleH = height / baseH;
            double scale = Math.Min(scaleW, scaleH);
            scale = Math.Clamp(scale, 0.8, 1.6);

            // 🟦 dynamic frame size
            _frame.WidthRequest = Math.Clamp(width * 0.6, 300, 600);
            _frame.HeightRequest = Math.Clamp(height * 0.35, 200, 450);

            // 🟦 dynamic fonts
            _titleLabel.FontSize = 22 * scale;
            _messageLabel.FontSize = 18 * scale;
            _entry.FontSize = 18 * scale;
            _okButton.FontSize = 18 * scale;
            _cancelButton.FontSize = 18 * scale;
        }
    }
}
