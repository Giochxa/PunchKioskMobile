using PunchKioskMobile.Views;

namespace PunchKioskMobile;

public partial class App : Application
{
    public App(AppShell shell)
    {
        InitializeComponent();
        MainPage = shell; // sets main navigation structure
    }

    protected override void OnStart()
    {
        base.OnStart();
        Console.WriteLine("PunchKioskMobile started.");
    }

    protected override void OnSleep()
    {
        base.OnSleep();
        Console.WriteLine("App sleeping...");
    }

    protected override void OnResume()
    {
        base.OnResume();
        Console.WriteLine("App resumed.");
    }
}
