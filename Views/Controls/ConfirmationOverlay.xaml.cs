namespace PunchKioskMobile.Views.Controls;

public partial class ConfirmationOverlay : ContentView
{
    public static readonly BindableProperty InitialsProperty =
        BindableProperty.Create(nameof(Initials), typeof(string), typeof(ConfirmationOverlay), string.Empty);

    public string Initials
    {
        get => (string)GetValue(InitialsProperty);
        set => SetValue(InitialsProperty, value);
    }

    public ConfirmationOverlay()
    {
        InitializeComponent();
    }
}
