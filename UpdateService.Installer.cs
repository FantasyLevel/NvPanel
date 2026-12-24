using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NvPanel;

public static partial class UpdateService
{
    // ---------- apply / rollback / offline packages ----------

    /// <summary>Starts a hidden PowerShell helper that waits for this process to exit, extracts the zip over the app folder and relaunches it.</summary>
    public static void StartApplyScript(string zipPath)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException(Loc.T("Unable to determine the current executable path."));
        string targetDir = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
        string workDir = UpdatesDir;
        Directory.CreateDirectory(workDir);
        string scriptPath = Path.Combine(workDir, "apply-update.ps1");
        const string script = """
param([int]$pidToWait, [string]$zip, [string]$target, [string]$exe)
$ErrorActionPreference = 'Stop'
try { Wait-Process -Id $pidToWait -Timeout 30 -ErrorAction SilentlyContinue } catch { }
Start-Sleep -Milliseconds 600
$stage = Join-Path $env:TEMP ('NvPanelUpdate_' + [guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $zip -DestinationPath $stage -Force
$newExe = Get-ChildItem -LiteralPath $stage -Recurse -Filter 'NvPanel.exe' | Select-Object -First 1
if (-not $newExe) { exit 1 }
try {
    $srcDir = $newExe.Directory.FullName
    Copy-Item -Path (Join-Path $srcDir '*') -Destination $target -Recurse -Force
    Start-Process -FilePath $exe -WorkingDirectory $target
} catch {
    Start-Process -FilePath $newExe.FullName -WorkingDirectory $newExe.Directory.FullName
}
Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath ($zip + '.sha256') -Force -ErrorAction SilentlyContinue
""";
        File.WriteAllText(scriptPath, script, new System.Text.UTF8Encoding(false));
        StartHiddenPowerShell(scriptPath,
            ("-pidToWait", Environment.ProcessId.ToString()),
            ("-zip", zipPath),
            ("-target", targetDir),
            ("-exe", exe));
    }

    public static string RollbackRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NVPanel", "rollback");

    public static (string Version, string Path)? GetRollbackInfo()
    {
        try
        {
            if (!Directory.Exists(RollbackRoot)) return null;
            foreach (string dir in Directory.GetDirectories(RollbackRoot).OrderByDescending(Directory.GetLastWriteTimeUtc))
            {
                if (File.Exists(Path.Combine(dir, "NvPanel.exe")))
                    return (Path.GetFileName(dir), dir);
            }
        }
        catch { }
        return null;
    }

    /// <summary>Copies the whole current app folder (excluding nothing inside it) into %LOCALAPPDATA%\NVPanel\rollback\&lt;version&gt;.</summary>
    public static bool BackupCurrentApp(string currentVersion)
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;
            string src = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
            if (Directory.Exists(RollbackRoot)) Directory.Delete(RollbackRoot, true);
            string safe = string.Concat(currentVersion.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
            if (string.IsNullOrWhiteSpace(safe)) safe = "previous";
            string dst = Path.Combine(RollbackRoot, safe);
            CopyDirectory(src, dst);
            return File.Exists(Path.Combine(dst, "NvPanel.exe"));
        }
        catch { return false; }
    }

    private static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (string file in Directory.GetFiles(src))
            File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
        foreach (string dir in Directory.GetDirectories(src))
            CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
    }

    /// <summary>Restores the saved previous app version over the current app folder and relaunches it; settings stay untouched.</summary>
    public static void StartRollbackScript(string backupDir)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException(Loc.T("Unable to determine the current executable path."));
        string targetDir = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
        string workDir = UpdatesDir;
        Directory.CreateDirectory(workDir);
        string scriptPath = Path.Combine(workDir, "apply-rollback.ps1");
        const string script = """
param([int]$pidToWait, [string]$backup, [string]$target, [string]$exe)
$ErrorActionPreference = 'Stop'
try { Wait-Process -Id $pidToWait -Timeout 30 -ErrorAction SilentlyContinue } catch { }
Start-Sleep -Milliseconds 600
Copy-Item -Path (Join-Path $backup '*') -Destination $target -Recurse -Force
Start-Process -FilePath $exe -WorkingDirectory $target
""";
        File.WriteAllText(scriptPath, script, new System.Text.UTF8Encoding(false));
        StartHiddenPowerShell(scriptPath,
            ("-pidToWait", Environment.ProcessId.ToString()),
            ("-backup", backupDir),
            ("-target", targetDir),
            ("-exe", exe));
    }

    /// <summary>Copies an offline portable zip into the updates folder, validates it and returns its version and SHA256.</summary>
    public static async Task<(string Version, string ZipPath, string Sha256, bool SameAsCurrent)> PrepareOfflinePackageAsync(string sourceZip)
    {
        if (!File.Exists(sourceZip))
            throw new FileNotFoundException(Loc.T("The selected file was not found."), sourceZip);
        string? version = await Task.Run(() => InspectZipVersion(sourceZip));
        if (version == null)
            throw new InvalidDataException(Loc.T("The selected file is not a valid NV Panel portable package (missing NvPanel.exe)."));
        Directory.CreateDirectory(UpdatesDir);
        string dest = Path.Combine(UpdatesDir, $"offline-{Guid.NewGuid():N}.zip");
        File.Copy(sourceZip, dest, true);
        string sha = await Task.Run(() => ComputeSha256(dest));
        return (version, dest, sha, string.Equals(version, CurrentVersionString, StringComparison.OrdinalIgnoreCase));
    }

    private static string? InspectZipVersion(string zipPath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var exeEntry = zip.Entries.FirstOrDefault(e => e.Name.Equals("NvPanel.exe", StringComparison.OrdinalIgnoreCase));
            var priEntry = zip.Entries.FirstOrDefault(e => e.Name.Equals("resources.pri", StringComparison.OrdinalIgnoreCase));
            if (exeEntry == null || priEntry == null) return null;
            string tmp = Path.Combine(Path.GetTempPath(), "NvPanelInspect_" + Guid.NewGuid().ToString("N") + ".exe");
            exeEntry.ExtractToFile(tmp, true);
            var vi = FileVersionInfo.GetVersionInfo(tmp);
            string ver = $"{vi.FileMajorPart}.{vi.FileMinorPart}.{vi.FileBuildPart}";
            try { File.Delete(tmp); } catch { }
            return ver;
        }
        catch { return null; }
    }

    private static void StartHiddenPowerShell(string scriptPath, params (string Name, string Value)[] args)
    {
        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-WindowStyle");
        psi.ArgumentList.Add("Hidden");
        psi.ArgumentList.Add("-File");
        psi.ArgumentList.Add(scriptPath);
        foreach (var (name, value) in args)
        {
            psi.ArgumentList.Add(name);
            psi.ArgumentList.Add(value);
        }
        Process.Start(psi);
    }
}
