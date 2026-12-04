using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using PunchKioskMobile.Data.Repositories;
using PunchKioskMobile.Models;
using PunchKioskMobile.Services;

using CommunityToolkit.Mvvm.Messaging;

namespace PunchKioskMobile.ViewModels
{
    public partial class EmployeeListViewModel : BaseViewModel
    {
        private readonly IEmployeeRepository _repo;
        private readonly ISyncService _sync;
        private readonly SemaphoreSlim _operationLock = new(1, 1);

        [ObservableProperty]
        private ObservableCollection<Employee> employees = new();

        [ObservableProperty]
        private string searchName = string.Empty;

        [ObservableProperty]
        private string searchPersonalId = string.Empty;

        [ObservableProperty]
        private string selectedActiveFilter = "All";

        public IAsyncRelayCommand RefreshFromServerCommand { get; }
        public IAsyncRelayCommand FilterEmployeesCommand { get; }
        public IAsyncRelayCommand LoadCommand { get; }

        public EmployeeListViewModel(IEmployeeRepository repo, ISyncService sync)
        {
            _repo = repo;
            _sync = sync;
            Title = "Employees";

            RefreshFromServerCommand = new AsyncRelayCommand(RefreshFromServerAsync);
            FilterEmployeesCommand = new AsyncRelayCommand(FilterEmployeesAsync);
            LoadCommand = new AsyncRelayCommand(LoadAsync);

            WeakReferenceMessenger.Default.Register<EmployeeListViewModel, PunchesSyncedMessage>(this, static (recipient, _) =>
            {
                MainThread.BeginInvokeOnMainThread(async () => await recipient.ReloadFromLocalAsync());
            });
        }

        public async Task LoadAsync()
        {
            await RunExclusiveAsync(async () =>
            {
                IsBusy = true;
                var list = await _repo.GetAllAsync();
                Employees = new ObservableCollection<Employee>(list.OrderBy(e => e.FullName));
            }, setBusyFalse: true);
        }

        private async Task ReloadFromLocalAsync()
        {
            await RunExclusiveAsync(async () =>
            {
                var list = await _repo.GetAllAsync();
                Employees = new ObservableCollection<Employee>(list.OrderBy(e => e.FullName));
            });
        }

        private async Task RefreshFromServerAsync()
        {
            await RunExclusiveAsync(async () =>
            {
                IsBusy = true;
                await _sync.SyncEmployeesAsync();
                var list = await _repo.GetAllAsync();
                Employees = new ObservableCollection<Employee>(list.OrderBy(e => e.FullName));
            }, setBusyFalse: true);
        }

        private async Task FilterEmployeesAsync()
        {
            await RunExclusiveAsync(async () =>
            {
                IsBusy = true;
                var list = await _repo.GetAllAsync();

                if (!string.IsNullOrWhiteSpace(SearchName))
                    list = list.Where(e => e.FullName.Contains(SearchName, StringComparison.OrdinalIgnoreCase)).ToList();

                if (!string.IsNullOrWhiteSpace(SearchPersonalId))
                    list = list.Where(e => !string.IsNullOrWhiteSpace(e.PersonalId) &&
                                           e.PersonalId.Contains(SearchPersonalId, StringComparison.OrdinalIgnoreCase)).ToList();

                if (SelectedActiveFilter == "Active Only")
                    list = list.Where(e => e.IsActive).ToList();
                else if (SelectedActiveFilter == "Inactive Only")
                    list = list.Where(e => !e.IsActive).ToList();

                Employees = new ObservableCollection<Employee>(list.OrderBy(e => e.FullName));
            }, setBusyFalse: true);
        }

        private async Task RunExclusiveAsync(Func<Task> action, bool setBusyFalse = false)
        {
            if (!await _operationLock.WaitAsync(0))
                return;

            try
            {
                await action();
            }
            finally
            {
                if (setBusyFalse)
                    IsBusy = false;

                _operationLock.Release();
            }
        }

        partial void OnSearchNameChanged(string value)
        {
            FilterEmployeesCommand.Execute(null);
        }

        partial void OnSearchPersonalIdChanged(string value)
        {
            FilterEmployeesCommand.Execute(null);
        }

        partial void OnSelectedActiveFilterChanged(string value)
        {
            FilterEmployeesCommand.Execute(null);
        }
    }
}
