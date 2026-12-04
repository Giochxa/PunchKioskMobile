using PunchKioskMobile.Services;
using PunchKioskMobile.ViewModels;

namespace PunchKioskMobile.Views.Pages
{
    public partial class SyncSettingsPage : ContentPage
    {
        private readonly IKioskHeartbeatService _heartbeat;

        public SyncSettingsPage(SyncSettingsViewModel viewModel, IKioskHeartbeatService heartbeat)
        {
            InitializeComponent();
            _heartbeat = heartbeat;
            BindingContext = viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _heartbeat.SetCurrentPage("Settings");
        }
    }
}
