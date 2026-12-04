using PunchKioskMobile.Models;
using PunchKioskMobile.Services;
using PunchKioskMobile.ViewModels;

namespace PunchKioskMobile.Views.Pages;

public partial class EmployeeListPage : ContentPage
{
    private readonly IKioskHeartbeatService _heartbeat;

    public EmployeeListPage(EmployeeListViewModel viewModel, IKioskHeartbeatService heartbeat)
    {
        InitializeComponent();
        _heartbeat = heartbeat;
        BindingContext = viewModel;
        Content = CreateContent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _heartbeat.SetCurrentPage("EmployeeList");
        if (BindingContext is EmployeeListViewModel vm)
            await vm.LoadAsync();
    }

    private View CreateContent()
    {
        var header = new Label
        {
            Text = "👥 Employee List",
            FontSize = 20,
            TextColor = Colors.White,
            FontAttributes = FontAttributes.Bold,
            HorizontalOptions = LayoutOptions.Center
        };

        var refreshButton = new Button
        {
            Text = "⬇️ Refresh",
            BackgroundColor = Color.FromArgb("#4CAF50"),
            TextColor = Colors.White,
            CornerRadius = 6,
            HeightRequest = 42,
            HorizontalOptions = LayoutOptions.Fill
        };
        refreshButton.SetBinding(Button.CommandProperty, nameof(EmployeeListViewModel.RefreshFromServerCommand));

        var filterButton = new Button
        {
            Text = "🎯 Apply Filters",
            BackgroundColor = Color.FromArgb("#1976D2"),
            TextColor = Colors.White,
            CornerRadius = 6,
            HeightRequest = 42,
            HorizontalOptions = LayoutOptions.Fill
        };
        filterButton.SetBinding(Button.CommandProperty, nameof(EmployeeListViewModel.FilterEmployeesCommand));

        var buttons = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
            HorizontalOptions = LayoutOptions.Center,
        };
        buttons.Add(refreshButton, 0, 0);
        buttons.Add(filterButton, 1, 0);

        var nameEntry = CreateFilterEntry("Full Name");
        nameEntry.SetBinding(Entry.TextProperty, nameof(EmployeeListViewModel.SearchName));

        var personalIdEntry = CreateFilterEntry("Personal ID");
        personalIdEntry.SetBinding(Entry.TextProperty, nameof(EmployeeListViewModel.SearchPersonalId));

        var activePicker = new Picker
        {
            Title = "Active Status",
            TextColor = Colors.White,
            BackgroundColor = Color.FromArgb("#333333"),
            HeightRequest = 36
        };
        activePicker.Items.Add("All");
        activePicker.Items.Add("Active Only");
        activePicker.Items.Add("Inactive Only");
        activePicker.SetBinding(Picker.SelectedItemProperty, nameof(EmployeeListViewModel.SelectedActiveFilter));

        var filtersGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto)
            },
            ColumnSpacing = 8,
            RowSpacing = 6
        };
        filtersGrid.Add(nameEntry, 0, 0);
        filtersGrid.Add(personalIdEntry, 1, 0);
        filtersGrid.Add(activePicker, 0, 1);
        Grid.SetColumnSpan(activePicker, 2);

        var filtersFrame = new Frame
        {
            BackgroundColor = Color.FromArgb("#2A2A2A"),
            Padding = 8,
            CornerRadius = 10,
            BorderColor = Color.FromArgb("#444444"),
            Margin = new Thickness(0, 5),
            Content = filtersGrid
        };

        var collectionView = new CollectionView
        {
            BackgroundColor = Color.FromArgb("#1E1E1E"),
            Margin = new Thickness(0, 5, 0, 10),
            VerticalOptions = LayoutOptions.Fill,
            ItemTemplate = CreateEmployeeTemplate()
        };
        collectionView.SetBinding(ItemsView.ItemsSourceProperty, nameof(EmployeeListViewModel.Employees));

        return new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 15,
                Spacing = 12,
                Children =
                {
                    header,
                    buttons,
                    filtersFrame,
                    collectionView
                }
            }
        };
    }

    private static Entry CreateFilterEntry(string placeholder) =>
        new()
        {
            Placeholder = placeholder,
            BackgroundColor = Color.FromArgb("#333333"),
            TextColor = Colors.White,
            PlaceholderColor = Color.FromArgb("#888888"),
            HeightRequest = 36
        };

    private static DataTemplate CreateEmployeeTemplate()
    {
        return new DataTemplate(() =>
        {
            var fullName = new Label
            {
                FontSize = 16,
                FontAttributes = FontAttributes.Bold,
                TextColor = Colors.White
            };
            fullName.SetBinding(Label.TextProperty, nameof(Employee.FullName));

            var notificationIcon = new Grid
            {
                WidthRequest = 22,
                HeightRequest = 22,
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions = LayoutOptions.Center
            };
            notificationIcon.Children.Add(new GraphicsView
            {
                Drawable = new BellIconDrawable(),
                WidthRequest = 22,
                HeightRequest = 22,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            });
            notificationIcon.SetBinding(VisualElement.IsVisibleProperty, nameof(Employee.HasActiveKioskNote));

            var headerRow = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                },
                ColumnSpacing = 10
            };
            headerRow.Add(fullName, 0, 0);
            headerRow.Add(notificationIcon, 1, 0);

            var personalId = new Label
            {
                FontSize = 13,
                TextColor = Color.FromArgb("#BBBBBB"),
                LineBreakMode = LineBreakMode.TailTruncation
            };
            personalId.SetBinding(Label.TextProperty, new Binding(nameof(Employee.PersonalId), stringFormat: "Personal ID: {0}"));

            var uniqueId = new Label
            {
                FontSize = 12,
                TextColor = Color.FromArgb("#999999")
            };
            uniqueId.SetBinding(Label.TextProperty, new Binding(nameof(Employee.UniqueId), stringFormat: "Unique ID: {0}"));

            var leftDetails = new VerticalStackLayout
            {
                Spacing = 0,
                VerticalOptions = LayoutOptions.Start,
                Children =
                {
                    personalId,
                    uniqueId
                }
            };

            var birthday = new Label
            {
                FontSize = 12,
                TextColor = Color.FromArgb("#999999"),
                HorizontalTextAlignment = TextAlignment.End
            };
            birthday.SetBinding(Label.TextProperty, new Binding(nameof(Employee.BirthDateText), stringFormat: "Birthday: {0}"));

            var activeStatus = new Label
            {
                FontSize = 12,
                TextColor = Color.FromArgb("#AAAAAA"),
                HorizontalTextAlignment = TextAlignment.End
            };
            activeStatus.SetBinding(Label.TextProperty, new Binding(nameof(Employee.ActiveStatusText), stringFormat: "Status: {0}"));

            var rightDetails = new VerticalStackLayout
            {
                Spacing = 0,
                VerticalOptions = LayoutOptions.Start,
                Children =
                {
                    birthday,
                    activeStatus
                }
            };

            var detailsRow = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                },
                ColumnSpacing = 12
            };
            detailsRow.Add(leftDetails, 0, 0);
            detailsRow.Add(rightDetails, 1, 0);

            return new Frame
            {
                BorderColor = Color.FromArgb("#444444"),
                CornerRadius = 10,
                Padding = 10,
                Margin = 5,
                BackgroundColor = Color.FromArgb("#222222"),
                Content = new VerticalStackLayout
                {
                    Children =
                    {
                        headerRow,
                        detailsRow
                    }
                }
            };
        });
    }

    private sealed class BellIconDrawable : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            var scale = Math.Min(dirtyRect.Width, dirtyRect.Height) / 24f;
            var offsetX = (dirtyRect.Width - 24f * scale) / 2f;
            var offsetY = (dirtyRect.Height - 24f * scale) / 2f;

            canvas.SaveState();
            canvas.Translate(offsetX, offsetY);
            canvas.Scale(scale, scale);
            canvas.StrokeColor = Colors.White;
            canvas.StrokeSize = 2f;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;

            var bell = new PathF();
            bell.MoveTo(18, 8);
            bell.CurveTo(18, 4.7f, 15.3f, 2, 12, 2);
            bell.CurveTo(8.7f, 2, 6, 4.7f, 6, 8);
            bell.CurveTo(6, 15, 3, 17, 3, 17);
            bell.LineTo(21, 17);
            bell.CurveTo(21, 17, 18, 15, 18, 8);
            canvas.DrawPath(bell);

            var clapper = new PathF();
            clapper.MoveTo(13.7f, 21);
            clapper.CurveTo(13.4f, 21.6f, 12.7f, 22, 12, 22);
            clapper.CurveTo(11.3f, 22, 10.6f, 21.6f, 10.3f, 21);
            canvas.DrawPath(clapper);
            canvas.RestoreState();
        }
    }

    private void OnActiveStatusChanged(object sender, EventArgs e)
    {
        if (BindingContext is EmployeeListViewModel vm && sender is Picker picker)
            vm.SelectedActiveFilter = picker.SelectedItem?.ToString() ?? "All";
    }
}
