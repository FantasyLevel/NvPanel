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
    private void InstallWindowHook()
    {
        if (_hwnd == IntPtr.Zero) return;
        _wndProc = MainWndProc;
        _originalWndProc = SetWindowLongPtr(_hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(_wndProc));
    }

    private void RemoveWindowHook()
    {
        if (_hwnd != IntPtr.Zero && _originalWndProc != IntPtr.Zero)
        {
            SetWindowLongPtr(_hwnd, GWLP_WNDPROC, _originalWndProc);
            _originalWndProc = IntPtr.Zero;
        }
        GC.KeepAlive(_wndProc);
    }

    private IntPtr MainWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        // Closing the window sends it to the tray instead of exiting, unless the user chose Exit.
        if (msg == WM_CLOSE && !_exiting)
        {
            HideToTray();
            return IntPtr.Zero;
        }
        IntPtr result = CallWindowProc(_originalWndProc, hWnd, msg, wParam, lParam);
        // Minimizing also sends the window to the tray; the app keeps monitoring in the background.
        if (msg == WM_SIZE && wParam.ToInt32() == SIZE_MINIMIZED && !_exiting)
        {
            HideToTray();
        }
        return result;
    }

    private void HideToTray()
    {
        if (_closed) return;
        ShowWindow(_hwnd, SW_HIDE);
        if (!_trayHintShown)
        {
            _trayHintShown = true;
            _tray?.ShowBalloon("NV Panel", Loc.T("NV Panel is still monitoring in the background. Right-click the tray icon to exit."));
        }
    }

    private void RestoreFromTray()
    {
        if (_closed || _hwnd == IntPtr.Zero) return;
        ShowWindow(_hwnd, SW_RESTORE);
        ShowWindow(_hwnd, SW_SHOW);
        SetForegroundWindow(_hwnd);
        Activate();
        ScheduleUpdateCheck();
        if (AppSettings.Current.SetupCompleted) ApplyMiniMonitorSetting();
    }

    private void OpenPanelSettingsFromTray()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            RestoreFromTray();
            SelectPage("panel");
        });
    }

    private void CheckForUpdatesFromTray()
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            RestoreFromTray();
            await Task.Delay(250);
            await UpdateUI.CheckAsync(RootGrid.XamlRoot, true);
        });
    }

    private void OnMiniMonitorChanged()
    {
        DispatcherQueue.TryEnqueue(ApplyMiniMonitorSetting);
    }

    private void OnAdvancedMenuChanged()
    {
        OnVisibilityChanged();
        _mini?.SetAdvancedEnabled(Elevation.IsAdministrator() && AppSettings.Current.AdvancedMenuEnabled);
    }

    private void ApplyMiniMonitorSetting()
    {
        if (_closed) return;
        bool want = AppSettings.Current.ShowMiniMonitor;
        if (want && _mini == null)
        {
            _mini = new MiniMonitorWindow();
            _mini.SetAdvancedEnabled(Elevation.IsAdministrator() && AppSettings.Current.AdvancedMenuEnabled);
            _mini.Activate();
            UpdateTelemetry();
        }
        else if (!want && _mini != null)
        {
            var mini = _mini;
            _mini = null;
            mini.ForceClose();
        }
    }

    private void ExitFromTray()
    {
        if (_closed) return;
        _exiting = true;
        Close();
    }

}
