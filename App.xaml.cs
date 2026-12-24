using Microsoft.UI.Xaml;

namespace NvPanel;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();
        Logger.Info($"NV Panel {AppVersion.Display} starting (admin={Elevation.IsAdministrator()})");
        UnhandledException += (_, e) =>
        {
            Logger.Error("Unhandled UI exception", e.Exception);
            TryRestoreFan();
            e.Handled = true;
            try { MainWindow?.Close(); } catch { }
            Environment.Exit(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Logger.Error("Fatal unhandled exception", e.ExceptionObject as Exception);
            TryRestoreFan();
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Logger.Error("Unobserved task exception", e.Exception);
            e.SetObserved();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            Logger.Info("Process exit");
            TryRestoreFan();
        };
    }

    private static void TryRestoreFan()
    {
        try { NvContext.RestoreFanOnExit(); } catch { }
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

        try
        {
            var window = new MainWindow(startInTray);
            MainWindow = window;
            if (showWizard) window.ShowSetupWizard();
            if (startInTray) window.HideOnStartup();
            else window.Activate();
            Logger.Info("Main window ready");
        }
        catch (Exception ex)
        {
            Logger.Error("Startup failed", ex);
            TryRestoreFan();
            throw;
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
