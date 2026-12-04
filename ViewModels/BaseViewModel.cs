using CommunityToolkit.Mvvm.ComponentModel;

namespace PunchKioskMobile.ViewModels;

// Base class for all ViewModels – provides property change notification
public partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool isBusy;

    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    private string title = string.Empty;
}
