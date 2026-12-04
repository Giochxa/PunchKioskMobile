using Android.App;
using Android.Content.PM;
using Android.Content;
using Android.OS;
namespace PunchKioskMobile 
{ 
    [Activity(
        Theme = "@style/PunchKiosk.StartupTheme",
        MainLauncher = true,
        Exported = true,
        // Home and app-icon launches must share one MAUI window across tasks.
        LaunchMode = LaunchMode.SingleInstance,
        ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation |
            ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize |
            ConfigChanges.Density)]
    [IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { Intent.CategoryHome, Intent.CategoryDefault })]
    public class MainActivity : MauiAppCompatActivity
    {
    }
}
