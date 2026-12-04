using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using PunchKioskMobile.Data.LocalDb;
using PunchKioskMobile.Models;
using PunchKioskMobile.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;

using CommunityToolkit.Mvvm.Messaging;

namespace PunchKioskMobile.ViewModels
{
    public partial class SyncStatusViewModel : ObservableObject
    {
        private readonly AppDbContext _db;
        private readonly ISyncService _syncService;

        [ObservableProperty] private ObservableCollection<PunchRecord> punches = new();

        // 🧩 Filter properties
        [ObservableProperty] private string searchName = string.Empty;
        [ObservableProperty] private string searchPersonalId = string.Empty;
        [ObservableProperty] private DateTime? fromDate = null;
        [ObservableProperty] private DateTime? toDate = null;
        [ObservableProperty] private bool? showSyncedOnly = null; // null = all, true = only synced, false = only unsynced

        public IAsyncRelayCommand LoadPunchesCommand { get; }
        public IAsyncRelayCommand PushPunchesCommand { get; }
        public IAsyncRelayCommand FilterPunchesCommand { get; }
        public IAsyncRelayCommand ClearAllPunchesCommand { get; }

        public SyncStatusViewModel(AppDbContext db, ISyncService syncService)
        {
            _db = db;
            _syncService = syncService;

            LoadPunchesCommand = new AsyncRelayCommand(LoadPunchesAsync);
            PushPunchesCommand = new AsyncRelayCommand(PushPunchesAsync);
            FilterPunchesCommand = new AsyncRelayCommand(FilterPunchesAsync);
            ClearAllPunchesCommand = new AsyncRelayCommand(ClearAllPunchesAsync);

            // ✅ Subscribe for background sync notification
            WeakReferenceMessenger.Default.Register<SyncStatusViewModel, PunchesSyncedMessage>(this, static (recipient, _) =>
            {
                MainThread.BeginInvokeOnMainThread(async () => await recipient.LoadPunchesAsync());
            });

            _ = LoadPunchesAsync();
        }

        private async Task LoadPunchesAsync()
        {
            try
            {
                // ✅ Always requery from database to get latest IsSynced flags
                var list = await _db.PunchRecords
                    .Include(p => p.Employee)
                    .OrderByDescending(p => p.PunchTime)
                    .AsNoTracking() // <--- important: bypass EF cache
                    .ToListAsync();

                Punches = new ObservableCollection<PunchRecord>(list);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SyncStatusViewModel] Load error: {ex.Message}");
            }
        }

        private async Task PushPunchesAsync()
        {
            try
            {
                await _syncService.PushPunchesAsync();
                await LoadPunchesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SyncStatusViewModel] Push error: {ex.Message}");
            }
        }

        private async Task ClearAllPunchesAsync()
        {
            var page = App.Current?.MainPage;
            if (page is null)
                return;

            bool confirm = await page.DisplayAlert(
                "Confirm Delete",
                "Delete ALL punches from this device?",
                "Yes", "Cancel");

            if (!confirm)
                return;

            await _syncService.ClearAllPunchesAsync();
            await LoadPunchesAsync();
        }

        // 🧩 Filter punches based on criteria
        private async Task FilterPunchesAsync()
        {
            try
            {
                var query = _db.PunchRecords
                    .Include(p => p.Employee)
                    .AsNoTracking() // ✅ ensures fresh data each filter
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(SearchName))
                    query = query.Where(p => p.Employee != null && p.Employee.FullName.Contains(SearchName));

                if (!string.IsNullOrWhiteSpace(SearchPersonalId))
                    query = query.Where(p => p.Employee != null && p.Employee.PersonalId != null && p.Employee.PersonalId.Contains(SearchPersonalId));

                if (FromDate.HasValue)
                    query = query.Where(p => p.PunchTime.Date >= FromDate.Value);

                if (ToDate.HasValue)
                    query = query.Where(p => p.PunchTime.Date <= ToDate.Value);

                if (ShowSyncedOnly.HasValue)
                    query = query.Where(p => p.IsSynced == ShowSyncedOnly.Value);

                var filtered = await query
                    .OrderByDescending(p => p.PunchTime)
                    .ToListAsync();

                Punches = new ObservableCollection<PunchRecord>(filtered);
                Console.WriteLine($"[FilterPunchesAsync] Showing {Punches.Count} punches after filters.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FilterPunchesAsync] Error: {ex.Message}");
            }
        }
    }
}
