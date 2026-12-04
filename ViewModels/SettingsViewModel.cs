using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;

namespace PunchKioskMobile.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    [ObservableProperty] private string serverUrl = "https://yourserver.com";
    [ObservableProperty] private TimeSpan syncInterval = TimeSpan.FromMinutes(1);

    public SettingsViewModel()
    {
        Title = "Settings";
    }
}
