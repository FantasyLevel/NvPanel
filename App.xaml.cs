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
        // Single instance first: a second launch restores the existing window and exits
        // (no duplicate process and no unnecessary UAC prompt when an instance is already running).
        if (!SingleInstance.TryAcquire())
        {
            Environment.Exit(0);
            return;
        }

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

        // Administrator-only Advanced Controls stay hidden and disabled in standard mode until elevated again.
        if (!Elevation.IsAdministrator() && AppSettings.Current.AdvancedMenuEnabled)
            AppSettings.SetAdvancedMenuEnabled(false);

        bool startInTray = Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
        bool showWizard = !AppSettings.Current.SetupCompleted;
        if (showWizard) startInTray = false;

        var window = new MainWindow(startInTray);
        MainWindow = window;
        if (showWizard) window.ShowSetupWizard();
        if (startInTray)
        {
            window.HideOnStartup();
        }
        else
        {
            window.Activate();
        }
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
