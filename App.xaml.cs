using Microsoft.UI.Xaml;

namespace NvPanel;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The user opted in to administrator mode: request UAC elevation on every launch until revoked.
        if (AppSettings.Current.RunAsAdministrator && !Elevation.IsAdministrator())
        {
            if (Elevation.TryStartElevated(out _, out _))
            {
                Environment.Exit(0);
                return;
            }
            // UAC cancelled or failed: keep the setting and continue in standard mode.
        }

        MainWindow = new MainWindow();
        MainWindow.Activate();
    }

    /// <summary>Exits the running instance so the newly launched (elevated or standard) instance can take over.</summary>
    public static void ShutdownForRestart()
    {
        if (MainWindow is MainWindow window)
        {
            window.ExitForRestart();
        }
        else
        {
            Environment.Exit(0);
        }
    }
}
