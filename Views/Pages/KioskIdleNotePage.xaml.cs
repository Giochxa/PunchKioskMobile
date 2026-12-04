using PunchKioskMobile.Services;
using PunchKioskMobile.ViewModels;

namespace PunchKioskMobile.Views.Pages
{
    public partial class KioskIdleNotePage : ContentPage
    {
        private readonly KioskIdleNoteViewModel _viewModel;
        private readonly IKioskHeartbeatService _heartbeat;

        public KioskIdleNotePage(KioskIdleNoteViewModel viewModel, IKioskHeartbeatService heartbeat)
        {
            InitializeComponent();
            _heartbeat = heartbeat;
            BindingContext = _viewModel = viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _heartbeat.SetCurrentPage("Settings");

            if (_viewModel.LoadCommand.CanExecute(null))
                _viewModel.LoadCommand.Execute(null);
        }
    }
}
