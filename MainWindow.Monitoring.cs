using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using NvPanel.Views;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace NvPanel;

public sealed partial class MainWindow : Window
{
    private void TogglePauseMonitoring()
    {
        if (_closed) return;
        _monitoringPaused = !_monitoringPaused;
        if (_monitoringPaused)
        {
            // Safety: never leave a manual fan / fan curve running without the 85°C watchdog.
            _advanced?.StopAdvancedControls();
            _timer.Stop();
            SideStatusText.Text = Loc.T("Live monitoring paused");
            _lastTrayTooltip = "NV Panel · " + Loc.T("Paused");
            _tray?.SetTooltip(_lastTrayTooltip);
            _mini?.UpdateTelemetry(null, true);
        }
        else
        {
            _timer.Start();
            NvContext.Refresh();
            UpdateTelemetry();
        }
        SideFooterText.Text = BuildFooterText();
    }
    private void OnMonitoringChanged()
    {
        if (_closed) return;
        _timer.Interval = TimeSpan.FromMilliseconds(AppSettings.GetMonitoringIntervalMs());
        SideFooterText.Text = BuildFooterText();
    }
    private void UpdateTelemetry()
    {
        var api = NvContext.Api;
        if (api == null)
        {
            SideGpuName.Text = Loc.T("No NVIDIA GPU detected");
            SideStatusDot.Fill = Palette.Red;
            SideStatusText.Text = Loc.T("NVAPI unavailable");
            SideStatusText.Foreground = Palette.Red;
            SideTempText.Text = "—";
            SideUtilText.Text = NvContext.Error ?? Loc.T("NVAPI unavailable");
            UpdateLiveSurfaces("—", "GPU —", "VRAM —");
            return;
        }

        SideGpuName.Text = api.Info.DisplayName;
        SideStatusDot.Fill = Palette.AccentBright;
        SideStatusText.Text = Loc.T("NVAPI connected") + " · " + api.Info.DriverVersion;
        SideStatusText.Foreground = Palette.AccentBright;

        var t = NvContext.Telemetry;
        if (!_monitoringPaused) MonitorHistory.Record(t);
        string temp = t.HasTemperature ? $"{t.TemperatureC}°C" : "—";
        SideTempText.Text = temp;
        SideUtilText.Text = t.HasUtilization
            ? Loc.F("GPU {0}%  ·  VRAM {1} MB", t.GpuUtilization.ToString("0"), t.MemoryUsedMB)
            : t.HasMemory ? Loc.F("VRAM {0} / {1} MB", t.MemoryUsedMB, t.MemoryTotalMB) : Loc.T("Monitoring active");

        string util = t.HasUtilization ? $"GPU {t.GpuUtilization:0}%" : "GPU —";
        string vram = t.HasMemory ? $"VRAM {t.MemoryUsedMB} MB" : "VRAM —";
        UpdateLiveSurfaces(temp, util, vram);
    }

    private void UpdateLiveSurfaces(string temp, string util, string vram)
    {
        if (_monitoringPaused)
        {
            _mini?.UpdateTelemetry(null, true);
            return;
        }
        string tip = $"NV Panel · {temp} · {util} · {vram}";
        if (tip != _lastTrayTooltip)
        {
            _lastTrayTooltip = tip;
            _tray?.SetTooltip(tip);
        }
        _mini?.UpdateTelemetry(NvContext.Api != null ? NvContext.Telemetry : null, false);
    }
}
