using Microsoft.EntityFrameworkCore;
using PunchKioskMobile.Config;
using PunchKioskMobile.Data.LocalDb;
using PunchKioskMobile.Data.Repositories;
using PunchKioskMobile.Models;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.Maui.Networking;

namespace PunchKioskMobile.Services
{
    public class SyncService : ISyncService
    {
        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly HttpClient _http;
        //private readonly string _serverUrl;
        private readonly IConnectivityService _connectivity;

        public SyncService(
    IDbContextFactory<AppDbContext> dbFactory,
    IHttpClientFactory httpFactory,
    IConnectivityService connectivity)
        {
            _dbFactory = dbFactory;
            _http = httpFactory.CreateClient();
            _connectivity = connectivity;
        }
        private string BaseUrl => AppSettings.ServerBaseUrl.TrimEnd('/');

        // 🔹 Sync Employees
        public async Task SyncEmployeesAsync()
        {
            try
            {
                //if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
                //{
                //    Console.WriteLine("[SyncEmployees] Offline, skipping.");
                //    return;
                //}
                if (!_connectivity.IsConnected)
                {
                    Console.WriteLine("[SyncEmployees] Offline (no LAN/Internet), skipping.");
                    return;
                }

                var remote = await _http.GetFromJsonAsync<List<Employee>>($"{BaseUrl}/api/Employees");
                if (remote == null)
                {
                    Console.WriteLine("[SyncEmployees] Remote list is null.");
                    return;
                }

                await using var context = await _dbFactory.CreateDbContextAsync();

                var localEmployees = await context.Employees
                    .AsNoTracking()
                    .Select(e => new
                    {
                        e.UniqueId,
                        e.BirthDate,
                        e.IsActive
                    })
                    .ToListAsync();
                var localUniqueIds = localEmployees.Select(e => e.UniqueId).ToList();
                var localByUniqueId = localEmployees.ToDictionary(e => e.UniqueId);
                var localIdSet = localByUniqueId.Keys.ToHashSet();

                // HashSet for fast lookup
                var remoteIds = remote.Select(e => e.UniqueId).ToHashSet();
                var updatedCount = 0;
                var addedCount = 0;
                var deactivatedCount = 0;

                // ✅ 1. Update or insert employees from server
                foreach (var r in remote)
                {
                    if (localIdSet.Contains(r.UniqueId))
                    {
                        var localEmployee = localByUniqueId[r.UniqueId];
                        var birthDate = ToSqlDate(r.BirthDate);
                        var kioskNoteValidFrom = ToSqlDate(r.KioskNoteValidFrom);
                        var kioskNoteValidTo = ToSqlDate(r.KioskNoteValidTo);

                        if (localEmployee.BirthDate?.Date != r.BirthDate?.Date)
                        {
                            Console.WriteLine($"[SyncEmployees] Birthday update {r.UniqueId}: {FormatDate(localEmployee.BirthDate)} -> {FormatDate(r.BirthDate)}");
                        }

                        if (localEmployee.IsActive != r.IsActive)
                        {
                            Console.WriteLine($"[SyncEmployees] Active update {r.UniqueId}: {localEmployee.IsActive} -> {r.IsActive}");
                        }

                        var rows = await context.Database.ExecuteSqlInterpolatedAsync($"""
                            UPDATE Employees
                            SET FullName = {r.FullName},
                                PersonalId = {r.PersonalId},
                                BirthDate = {birthDate},
                                KioskNote = {r.KioskNote},
                                KioskNoteValidFrom = {kioskNoteValidFrom},
                                KioskNoteValidTo = {kioskNoteValidTo},
                                IsActive = {r.IsActive}
                            WHERE UniqueId = {r.UniqueId}
                            """);

                        updatedCount += rows;
                    }
                    else
                    {
                        var newEmp = new Employee
                        {
                            UniqueId = r.UniqueId,
                            FullName = r.FullName,
                            PersonalId = r.PersonalId,
                            BirthDate = r.BirthDate,
                            KioskNote = r.KioskNote,
                            KioskNoteValidFrom = r.KioskNoteValidFrom,
                            KioskNoteValidTo = r.KioskNoteValidTo,
                            IsActive = r.IsActive
                        };
                        await context.Employees.AddAsync(newEmp);
                        addedCount++;
                    }
                }

                // ✅ 2. Deactivate employees missing from server
                if (remote.Count > 0)
                {
                    foreach (var localUniqueId in localUniqueIds)
                    {
                        if (!remoteIds.Contains(localUniqueId))
                        {
                            deactivatedCount += await context.Employees
                                .Where(e => e.UniqueId == localUniqueId && e.IsActive)
                                .ExecuteUpdateAsync(setters => setters
                                    .SetProperty(e => e.IsActive, false));
                        }
                    }
                }

                // ✅ 3. Save all changes
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();
                Console.WriteLine($"✅ Synced {remote.Count} employees. Updated {updatedCount}, added {addedCount}, deactivated {deactivatedCount}.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SyncEmployees] Error: {ex}");
            }
        }

        private static string FormatDate(DateTime? value) =>
            value.HasValue ? value.Value.ToString("yyyy-MM-dd") : "null";

        private static string? ToSqlDate(DateTime? value) =>
            value.HasValue ? value.Value.ToString("yyyy-MM-dd") : null;


        // 🔹 Push Unsynced Punches
        public async Task<bool> PushPunchesAsync()
        {
            bool allSuccessful = true;

            try
            {
                //if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
                //{
                //    Console.WriteLine("[PushPunches] Offline, skipping.");
                //    return false;
                //}

                if (!_connectivity.IsConnected)
                {
                    Console.WriteLine("[PushPunches] Offline (no LAN/Internet), skipping.");
                    return false;
                }

                await using var context = await _dbFactory.CreateDbContextAsync();

                var unsynced = await context.PunchRecords
                    .Include(p => p.Employee)
                    .Where(p => !p.IsSynced)
                    .ToListAsync();

                if (!unsynced.Any())
                {
                    Console.WriteLine("[PushPunches] No unsynced punches found.");
                    return true; // nothing to sync = success
                }

                foreach (var punch in unsynced)
                {
                    try
                    {
                        // ---------------------------
                        //   Read image or skip it
                        // ---------------------------
                        string base64Image = string.Empty;

                        if (!string.IsNullOrEmpty(punch.ImagePath) && File.Exists(punch.ImagePath))
                        {
                            try
                            {
                                base64Image = Convert.ToBase64String(await File.ReadAllBytesAsync(punch.ImagePath));
                            }
                            catch (Exception ioEx)
                            {
                                Console.WriteLine($"[PushPunches] ⚠️ Failed to read image: {ioEx.Message}");
                            }
                        }
                        else
                        {
                            Console.WriteLine($"[PushPunches] ⚠️ Missing image: {punch.ImagePath}");
                        }

                        // ---------------------------
                        //   Build payload
                        // ---------------------------
                        var payload = new PunchRequestDto
                        {
                            PersonalId = punch.Employee?.PersonalId,
                            //PunchTime = punch.PunchTime,
                            //PunchTime = punch.PunchTime.AddHours(-4),
                            PunchTime = punch.PunchTime.ToUniversalTime(),
                            ImageBase64 = base64Image
                        };

                        // ---------------------------
                        //   Send to server
                        // ---------------------------
                        var response = await _http.PostAsJsonAsync($"{BaseUrl}/api/punches", payload);

                        if (response.IsSuccessStatusCode)
                        {
                            punch.IsSynced = true;
                            //punch.SyncedAt = DateTime.UtcNow.AddHours(4);
                            punch.SyncedAt = DateTime.UtcNow;
                            Console.WriteLine($"[PushPunches] ✅ Synced Punch ID={punch.Id}");
                        }
                        else
                        {
                            Console.WriteLine($"[PushPunches] ❌ Server error: {response.StatusCode}");
                            allSuccessful = false; // IMPORTANT: fail status
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[PushPunches] ❌ Error syncing punch {punch.Id}: {ex.Message}");
                        allSuccessful = false;
                    }
                }

                await context.SaveChangesAsync();
                var syncedCount = await context.PunchRecords.CountAsync(p => p.IsSynced);
                Console.WriteLine($"[PushPunches] Completed. Synced count: {syncedCount}");

                return allSuccessful; // return true ONLY if all synced
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PushPunches] Fatal error: {ex}");
                return false;
            }
        }

        public async Task ClearAllPunchesAsync()
        {
            try
            {
                await using var context = await _dbFactory.CreateDbContextAsync();
                var allPunches = await context.PunchRecords.ToListAsync();
                if (!allPunches.Any())
                {
                    Console.WriteLine("[ClearAllPunches] No punches found to delete.");
                    return;
                }

                context.PunchRecords.RemoveRange(allPunches);
                await context.SaveChangesAsync();

                Console.WriteLine($"🧹 Cleared {allPunches.Count} punches from local database.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ClearAllPunches] Error: {ex.Message}");
                return;
            }
        }

    }
}
