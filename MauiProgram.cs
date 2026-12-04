using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Camera;
using FFImageLoading.Maui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.LifecycleEvents;   // ✅ Added for OnResume / OnActivated hooks
using Microsoft.Maui.Storage;
using Plugin.Maui.Audio;
using PunchKioskMobile.Config;
using PunchKioskMobile.Data.LocalDb;
using PunchKioskMobile.Data.Repositories;
using PunchKioskMobile.Services;
using PunchKioskMobile.ViewModels;
using PunchKioskMobile.Views;
using PunchKioskMobile.Views.Pages;


using CommunityToolkit.Mvvm.Messaging;
using PunchKioskMobile.Models;

namespace PunchKioskMobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // ✅ Load saved preferences at startup
        AppSettings.Load();

        var builder = MauiApp.CreateBuilder();

        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseMauiCommunityToolkitCamera()
            .UseFFImageLoading()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if ANDROID
        builder.ConfigureMauiHandlers(handlers =>
        {
            handlers.AddHandler<UsbFallbackView, UsbFallbackViewHandler>();
            handlers.AddHandler<DirectUsbView, DirectUsbViewHandler>();
        });
#endif

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // ✅ Ensure local DB directory exists
        Directory.CreateDirectory(Path.GetDirectoryName(AppSettings.DatabasePath)!);


        builder.Services.AddScoped<HttpClient>();
        builder.Services.AddHttpClient<PunchViewModel>();


        // ✅ Register EF Core context factory
        builder.Services.AddDbContextFactory<AppDbContext>(opt =>
            opt.UseSqlite($"Data Source={AppSettings.DatabasePath}"));

        // ✅ HttpClient for API
        builder.Services.AddHttpClient<IApiService, ApiService>();

        // ✅ Repositories
        builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        builder.Services.AddScoped<IPunchRepository, PunchRepository>();

        // ✅ Core Services
        builder.Services.AddSingleton<IConnectivityService, ConnectivityService>();
        builder.Services.AddScoped<ISyncService, SyncService>();
        builder.Services.AddSingleton<ICameraService, CameraService>();
        builder.Services.AddSingleton<IFileService, FileService>();
        builder.Services.AddSingleton<IKioskHeartbeatService, KioskHeartbeatService>();

        // ✅ ViewModels
        builder.Services.AddTransient<PunchViewModel>();
        builder.Services.AddTransient<EmployeeListViewModel>();
        builder.Services.AddTransient<SyncStatusViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<SyncSettingsViewModel>();
        builder.Services.AddTransient<KioskIdleNoteViewModel>();

        // ✅ Pages
        builder.Services.AddTransient<AppShell>();
        builder.Services.AddTransient<PunchPage>();
        builder.Services.AddTransient<EmployeeListPage>();
        builder.Services.AddTransient<SyncStatusPage>();
        builder.Services.AddTransient<IntroPage>();
        builder.Services.AddTransient<SyncSettingsPage>();
        builder.Services.AddTransient<KioskIdleNotePage>();

        // ✅ Lifecycle hooks for resume/focus (instead of Application.Resumed)
        builder.ConfigureLifecycleEvents(events =>
        {
#if ANDROID
            events.AddAndroid(android => android
                .OnResume(activity =>
                {
                    var shell = Application.Current?.MainPage as AppShell;
                    shell?.ResetFlyoutLock();
                }));
#elif WINDOWS
            events.AddWindows(win => win
                .OnActivated((window, args) =>
                {
                    var shell = Application.Current?.MainPage as AppShell;
                    shell?.ResetFlyoutLock();
                }));
#endif
        });
        builder
    .UseMauiApp<App>()
    .UseMauiCommunityToolkit()
    .UseMauiCommunityToolkitMediaElement();

        builder.Services.AddSingleton(AudioManager.Current);

        var app = builder.Build();

        

        // ✅ Ensure database exists
        using (var scope = app.Services.CreateScope())
        {
            var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
            using var db = dbFactory.CreateDbContext();
            db.Database.EnsureCreated();
        }

        // ✅ Start background sync safely (checks if password prompt active)
        _ = Task.Run(() => StartDynamicBackgroundSyncAsync(app));
        app.Services.GetRequiredService<IKioskHeartbeatService>().Start();

        return app;
    }

    // 🔁 Background Sync — skips while password modal open
    private static async Task StartDynamicBackgroundSyncAsync(MauiApp app)
    {
        var connectivity = app.Services.GetRequiredService<IConnectivityService>();

        while (true)
        {
            try
            {
                var appShell = Application.Current?.MainPage as AppShell;

                // ⏸ Pause background sync if password prompt is open
                if (appShell != null && appShell.IsPrompting)
                {
                    System.Diagnostics.Debug.WriteLine("[BackgroundSync] Skipped while password prompt is open.");
                    await Task.Delay(1000);
                    continue;
                }

                if (connectivity.IsConnected)
                {
                    System.Diagnostics.Debug.WriteLine("[BackgroundSync] Sync tick started.");
                    using var scope = app.Services.CreateScope();
                    var sync = scope.ServiceProvider.GetRequiredService<ISyncService>();

                    await sync.SyncEmployeesAsync();
                    await sync.PushPunchesAsync();

                    WeakReferenceMessenger.Default.Send(new PunchesSyncedMessage());
                    System.Diagnostics.Debug.WriteLine("[BackgroundSync] Sync tick finished.");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[BackgroundSync] Skipped because device connectivity is unavailable.");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BackgroundSync] {ex}");
            }

            // 🕒 Dynamically re-read interval in case user changed it
            var interval = AppSettings.SyncInterval;
            if (interval < TimeSpan.FromSeconds(5))
                interval = TimeSpan.FromSeconds(5);
            System.Diagnostics.Debug.WriteLine($"[BackgroundSync] Sleeping for {interval.TotalMinutes} minutes");
            await Task.Delay(interval);
        }
    }
}
