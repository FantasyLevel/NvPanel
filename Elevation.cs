using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace NvPanel;

/// <summary>Administrator elevation helpers: detect, request UAC elevation and relaunch as a standard user.</summary>
public static class Elevation
{
    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    /// <summary>
    /// Starts a new elevated instance via UAC. Returns false when the user cancels (cancelled = true)
    /// or when the process could not be started (error contains the message).
    /// </summary>
    public static bool TryStartElevated(out bool cancelled, out string? error)
    {
        cancelled = false;
        error = null;
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            error = Loc.T("Unable to determine the current executable path.");
            return false;
        }
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory,
            });
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            cancelled = true;
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Starts a fresh instance with the normal (non-elevated) user token. explorer.exe runs as the
    /// logged-in standard user, so asking it to open the exe does not inherit our elevated token.
    /// </summary>
    public static bool TryStartUnelevated(out string? error)
    {
        error = null;
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            error = Loc.T("Unable to determine the current executable path.");
            return false;
        }
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + exe + "\"",
                UseShellExecute = false,
                WorkingDirectory = AppContext.BaseDirectory,
            });
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
