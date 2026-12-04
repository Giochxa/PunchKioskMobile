using CommunityToolkit.Maui.Camera;
using CommunityToolkit.Maui.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.Maui.Graphics;
using PunchKioskMobile.Config;
using PunchKioskMobile.Data.LocalDb;
using PunchKioskMobile.Models;
using PunchKioskMobile.Services;
using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.Messaging;

namespace PunchKioskMobile.ViewModels
{
    public partial class PunchViewModel : BaseViewModel
    {
        private readonly AppDbContext _db;
        private readonly ISyncService _sync;
        private readonly IConnectivityService _connectivity;
        private readonly IFileService _files;
        private readonly ICameraService _camera;
        private readonly IKioskHeartbeatService _heartbeat;
        

        [ObservableProperty] private string enteredId = string.Empty;
        [ObservableProperty] private string resultMessage = string.Empty;
        [ObservableProperty] private bool showConfirmation;
        [ObservableProperty] private string employeeInitials = string.Empty;
        [ObservableProperty] private string? photoPath;
        [ObservableProperty] private string successBirthdayNote = string.Empty;
        [ObservableProperty] private string successKioskNote = string.Empty;
        [ObservableProperty] private bool hasSuccessNotes;
        [ObservableProperty] private bool isBirthdayPunch;

        // 🟢 Server connection status properties
        [ObservableProperty] private string connectionStatus = "Checking...";
        [ObservableProperty] private Color connectionColor = Colors.Gray;
        [ObservableProperty] private bool showCaptureAnimation;

        public bool IsPunchSuccessful { get; set; } = false;
        public string? EmployeeFullName { get; set; }


        public PunchViewModel(AppDbContext db,
                              ISyncService sync,
                              IConnectivityService connectivity,
                              IFileService files,
                              ICameraService camera,
                              IKioskHeartbeatService heartbeat)
        {
            _db = db;
            _sync = sync;
            _connectivity = connectivity;
            _files = files;
            _camera = camera;
            _heartbeat = heartbeat;

            UpdateConnectionStatus(_heartbeat.IsServerConnected);
            _heartbeat.ConnectionChanged += (_, isConnected) =>
            {
                MainThread.BeginInvokeOnMainThread(() => UpdateConnectionStatus(isConnected));
            };

            WeakReferenceMessenger.Default.Register<PunchViewModel, ServerSettingsChangedMessage>(this, static async (recipient, _) =>
            {
                await recipient.CheckServerConnectionAsync();
            });
        }

        // -------------------- PUNCH SUBMISSION --------------------
        [RelayCommand]
        public async Task SubmitPunchAsync()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(EnteredId))
                {
                    ResultMessage = "გთხოვთ შეიყვანოთ თანამშრომლის ID.";
                    _heartbeat.SetCurrentPage("PunchError");
                    ClearSuccessOverlayDetails();
                    return;
                }

                var employee = await _db.Employees
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.UniqueId == EnteredId && e.IsActive);

                if (employee == null)
                {
                    ResultMessage = "არასწორი ID.";
                    _heartbeat.SetCurrentPage("PunchError");
                    ClearSuccessOverlayDetails();
                    return;
                }

                var captureTask = _camera.CapturePhotoAsync();

                // 🟢 Step 1 — Save punch instantly (local, fast)
                var punch = new PunchRecord
                {
                    EmployeeId = employee.Id,
                    PersonalId = employee.PersonalId,
                    //PunchTime = DateTime.UtcNow.AddHours(4),
                    PunchTime = DateTime.UtcNow,
                    IsSynced = false
                };

                _db.PunchRecords.Add(punch);
                await _db.SaveChangesAsync();

                // 🟢 Step 2 — Show immediate confirmation + clear UI
                EmployeeInitials = GetInitials(employee.FullName);
                SetSuccessOverlayDetails(employee);
                ResultMessage = $"Punch saved for {EmployeeInitials}";
                _heartbeat.SetCurrentPage("PunchSuccess");
                ShowConfirmation = true;

                PhotoPath = null;
                EnteredId = string.Empty;

                // 🟢 Step 3 — Background processing (capture + sync)
                _ = Task.Run(async () =>
                {
                    try
                    {
                        // --------------------------------------------------------
                        //  🟦  Capture Photo with retries + animation overlay
                        // --------------------------------------------------------
                        await MainThread.InvokeOnMainThreadAsync(() => ShowCaptureAnimation = true);

                        var capturedPath = await captureTask;
                        if (string.IsNullOrWhiteSpace(capturedPath) ||
                            !File.Exists(capturedPath) ||
                            new FileInfo(capturedPath).Length <= 500)
                        {
                            Console.WriteLine("[Punch] Empty or missing photo after camera retries.");
                            capturedPath = null;
                        }

                        await MainThread.InvokeOnMainThreadAsync(() => ShowCaptureAnimation = false);

                        // --------------------------------------------------------
                        //  🟧 If photo captured successfully → save it
                        // --------------------------------------------------------
                        if (!string.IsNullOrWhiteSpace(capturedPath))
                        {
                            punch.ImagePath = capturedPath;
                            _db.PunchRecords.Update(punch);
                            await _db.SaveChangesAsync();

                            MainThread.BeginInvokeOnMainThread(() =>
                            {
                                PhotoPath = capturedPath;
                                ResultMessage = $"Punch photo saved for {EmployeeInitials}";
                                WeakReferenceMessenger.Default.Send(new PhotoCapturedMessage(capturedPath));

                            });
                        }
                        else
                        {
                            Console.WriteLine("[Punch] ❌ Failed to capture a valid photo after retries.");
                            // You can set fallback message:
                            MainThread.BeginInvokeOnMainThread(() =>
                            {
                                
                                ResultMessage = $"Punch saved (no photo captured)";
                            });
                        }

                        // --------------------------------------------------------
                        //  🟩 Sync punches if online
                        // --------------------------------------------------------
                        if (_connectivity.IsConnected)
                        {
                            bool synced = await _sync.PushPunchesAsync();

                            if (synced)
                            {
                                punch.IsSynced = true;
                                //punch.SyncedAt = DateTime.UtcNow.AddHours(4);
                                punch.SyncedAt = DateTime.UtcNow;
                                _db.PunchRecords.Update(punch);
                                await _db.SaveChangesAsync();
                            }
                            else
                            {
                                Console.WriteLine("[SubmitPunch] ❌ Sync failed — punch left unsynced.");
                            }
                        }

                    }
                    catch (Exception ex)
                    {
                        _heartbeat.SetLastError(ex.Message);
                        Console.WriteLine($"[Background Punch Sync] {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                ResultMessage = $"Error during punch: {ex.Message}";
                _heartbeat.SetCurrentPage("PunchError");
                _heartbeat.SetLastError(ex.Message);
                ClearSuccessOverlayDetails();
            }
        }


        // -------------------- NUMERIC KEYPAD --------------------
        [RelayCommand]
        private void Number(string number) => EnteredId += number;

        [RelayCommand]
        private void Clear() => EnteredId = string.Empty;

        [RelayCommand]
        private void Backspace()
        {
            if (!string.IsNullOrEmpty(EnteredId))
                EnteredId = EnteredId[..^1];
        }

        // -------------------- SERVER CONNECTION MONITOR --------------------
        public async Task CheckServerConnectionAsync(string? urlOverride = null)
        {
            await _heartbeat.SendNowAsync();
            UpdateConnectionStatus(_heartbeat.IsServerConnected);
        }

        private void UpdateConnectionStatus(bool isConnected)
        {
            ConnectionStatus = isConnected ? "Connected" : "Offline";
            ConnectionColor = isConnected ? Colors.LimeGreen : Colors.Red;
        }


        // -------------------- HELPERS --------------------
        private static string GetInitials(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
                return string.Empty;

            var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return string.Join(".", parts.Select(n => char.ToUpperInvariant(n[0]))) + ".";
        }

        private void SetSuccessOverlayDetails(Employee employee)
        {
            var today = DateTime.Today;
            IsBirthdayPunch = employee.BirthDate.HasValue &&
                              employee.BirthDate.Value.Month == today.Month &&
                              employee.BirthDate.Value.Day == today.Day;

            SuccessBirthdayNote = IsBirthdayPunch
                ? "გილოცავთ დაბადების დღეს!"
                : string.Empty;

            SuccessKioskNote = IsKioskNoteValid(employee, today)
                ? employee.KioskNote?.Trim() ?? string.Empty
                : string.Empty;

            HasSuccessNotes = !string.IsNullOrWhiteSpace(SuccessBirthdayNote) ||
                              !string.IsNullOrWhiteSpace(SuccessKioskNote);
        }

        private static bool IsKioskNoteValid(Employee employee, DateTime today)
        {
            if (string.IsNullOrWhiteSpace(employee.KioskNote))
                return false;

            var validFrom = employee.KioskNoteValidFrom?.Date;
            var validTo = employee.KioskNoteValidTo?.Date;

            return (!validFrom.HasValue || today >= validFrom.Value) &&
                   (!validTo.HasValue || today <= validTo.Value);
        }

        private void ClearSuccessOverlayDetails()
        {
            SuccessBirthdayNote = string.Empty;
            SuccessKioskNote = string.Empty;
            HasSuccessNotes = false;
            IsBirthdayPunch = false;
        }

    }
}
