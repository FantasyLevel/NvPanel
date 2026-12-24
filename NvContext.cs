using NvPanel.Core;

namespace NvPanel;

public static class NvContext
{
    public static NvApi? Api { get; private set; }
    public static string? Error { get; private set; }
    public static GpuTelemetry Telemetry { get; private set; } = new();
    public static event Action? Updated;

    /// <summary>True while this app session has put the fans into manual mode.</summary>
    public static bool FanManualActive { get; private set; }
    public static int FanManualLevel { get; private set; }
    public const int FanWatchdogTemperatureC = 85;
    public static event Action<string>? FanAutoRestored;

    public static bool Available => Api != null;

    public static void SetFanManualState(bool active, int level)
    {
        FanManualActive = active;
        FanManualLevel = level;
    }

    /// <summary>Called on normal app exit: never leave the GPU with manual fan control from this session.</summary>
    public static void RestoreFanOnExit()
    {
        if (!FanManualActive) return;
        try { Api?.RestoreAutoFan(out _, out _); } catch { /* best effort */ }
        FanManualActive = false;
    }

    public static void Initialize()
    {
        try
        {
            Api = new NvApi();
            Telemetry = Api.ReadTelemetry();
            Error = null;
        }
        catch (Exception ex)
        {
            Api = null;
            Error = ex.Message;
            Logger.Error("NVAPI initialisation failed", ex);
        }
    }

    private static readonly SemaphoreSlim ApiGate = new(1, 1);
    private static bool _refreshing;

    public static void Refresh()
    {
        if (Api == null) return;
        ApiGate.Wait();
        try
        {
            ApplyTelemetry(Api.ReadTelemetry());
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            Logger.Error("NVAPI telemetry read failed", ex);
        }
        finally { ApiGate.Release(); }
        Updated?.Invoke();
    }

    /// <summary>Reads telemetry on a worker thread (NVAPI calls can block), then applies it on the caller/UI thread.</summary>
    public static async Task RefreshAsync()
    {
        if (Api == null || _refreshing) return;
        _refreshing = true;
        try
        {
            GpuTelemetry? sample = null;
            await ApiGate.WaitAsync();
            try
            {
                sample = await Task.Run(() => Api.ReadTelemetry());
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                Logger.Error("NVAPI telemetry read failed", ex);
            }
            finally { ApiGate.Release(); }
            if (sample != null) ApplyTelemetry(sample);
            Updated?.Invoke();
        }
        finally { _refreshing = false; }
    }

    private static void ApplyTelemetry(GpuTelemetry sample)
    {
        Telemetry = sample;
        if (FanManualActive && Telemetry.HasTemperature && Telemetry.TemperatureC >= FanWatchdogTemperatureC)
        {
            if (Api != null && Api.RestoreAutoFan(out _, out _))
            {
                FanManualActive = false;
                Telemetry = Api.ReadTelemetry();
                FanAutoRestored?.Invoke(Loc.F("GPU reached {0}°C; automatic fan control was restored", Telemetry.TemperatureC));
            }
        }
    }
}

public static class LegacyTools
{
    public const string ControlPanelPath = @"C:\Program Files\NVIDIA Corporation\Control Panel Client\nvcplui.exe";

    public static bool OpenLegacyControlPanel()
    {
        try
        {
            if (File.Exists(ControlPanelPath))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ControlPanelPath) { UseShellExecute = true });
                return true;
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("nvcplui.exe") { UseShellExecute = true });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool OpenWindowsDisplaySettings()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:display") { UseShellExecute = true });
            return true;
        }
        catch { return false; }
    }
}
