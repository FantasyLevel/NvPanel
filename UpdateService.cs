using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NvPanel;

public sealed record UpdateInfo(
    Version Version,
    string VersionString,
    string TagName,
    string Name,
    string Body,
    string HtmlUrl,
    string? PortableAssetUrl,
    long AssetSize,
    bool Prerelease);

/// <summary>
/// Checks GitHub Releases for newer versions (Atom feed, no API rate limits), caches updates silently,
/// verifies SHA256, applies portable updates with a rollback backup, and supports offline update packages.
/// </summary>
public static class UpdateService
{
    private const string RepoUrl = "https://github.com/FantasyLevel/NvPanel";
    private const string ReleasesAtomUrl = RepoUrl + "/releases.atom";
    private static readonly XNamespace AtomNs = "http://www.w3.org/2005/Atom";

    public static Version CurrentVersion => AppVersion.Numeric;

    public static string CurrentVersionString => AppVersion.Display;

    private static Version Normalize(Version v) => new(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build));

    private static string Format(Version v) => $"{v.Major}.{v.Minor}.{v.Build}";

    public static bool IsNewer(UpdateInfo candidate)
    {
        int cmp = candidate.Version.CompareTo(CurrentVersion);
        if (cmp != 0) return cmp > 0;
        // Same numeric core: compare suffixes. "1.9.3-pre" < "1.9.3" < "1.9.3a" < "1.9.3b".
        int curRank = SuffixRank(CurrentVersionString);
        int candRank = SuffixRank(candidate.VersionString);
        if (curRank != candRank) return candRank > curRank;
        if (curRank == 1) return false; // both are the same stable numeric version
        string[] currentParts = CurrentVersionString.Split('-', 2);
        string[] candidateParts = candidate.VersionString.Split('-', 2);
        if (curRank == 0)
        {
            return string.Compare(candidateParts.ElementAtOrDefault(1) ?? "", currentParts.ElementAtOrDefault(1) ?? "", StringComparison.OrdinalIgnoreCase) > 0;
        }
        // Letter patch: compare the part after the numeric core ("1.9.3a" -> "a").
        return string.Compare(Suffix(candidate.VersionString), Suffix(CurrentVersionString), StringComparison.OrdinalIgnoreCase) > 0;
    }

    private static int SuffixRank(string version)
    {
        string suffix = Suffix(version);
        if (suffix.Length == 0) return 1;      // stable release
        if (suffix.StartsWith('-')) return 0;  // pre-release (hybrid-beta)
        return 2;                              // letter/digit patch, e.g. 1.9.3a
    }

    private static string Suffix(string version)
    {
        var m = Regex.Match(version.Trim(), @"^\d+\.\d+\.\d+(.*)$");
        return m.Success ? m.Groups[1].Value : "";
    }

    private static HttpClient CreateClient(TimeSpan timeout, bool acceptJson)
    {
        var handler = new HttpClientHandler();
        string? proxy = Environment.GetEnvironmentVariable("HTTPS_PROXY")
                        ?? Environment.GetEnvironmentVariable("https_proxy")
                        ?? Environment.GetEnvironmentVariable("HTTP_PROXY")
                        ?? Environment.GetEnvironmentVariable("http_proxy");
        if (!string.IsNullOrWhiteSpace(proxy) && Uri.TryCreate(proxy, UriKind.Absolute, out var proxyUri))
        {
            handler.Proxy = new WebProxy(proxyUri);
            handler.UseProxy = true;
        }
        var client = new HttpClient(handler) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NVPanel-Updater/1.0");
        if (acceptJson) client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private static bool TryParseTag(string tag, out Version core, out bool prerelease, out string versionString)
    {
        versionString = tag.Trim().TrimStart('v', 'V');
        var m = Regex.Match(versionString, @"^(\d+)\.(\d+)\.(\d+)");
        if (m.Success)
        {
            core = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
            // Only hyphen suffixes (e.g. 1.9.4-beta) are preview builds. A trailing letter such as
            // 1.9.3a is a post-release patch and stays on the stable channel.
            prerelease = versionString.Length > m.Length && versionString[m.Length] == '-';
            return true;
        }
        core = new Version(0, 0, 0);
        prerelease = false;
        return false;
    }

    public static async Task<UpdateInfo?> GetLatestAsync(string channel = "stable", CancellationToken ct = default)
    {
        // Use the public Atom feed for releases instead of the REST API: unauthenticated API calls are limited
        // to 60/hour per IP, which is easy to hit behind shared NAT / proxies.
        using var http = CreateClient(TimeSpan.FromSeconds(15), acceptJson: false);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/atom+xml");
        // Cache-busting query avoids GitHub's edge cache serving a stale feed after a release is published or removed.
        string feedUrl = ReleasesAtomUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string xml = await http.GetStringAsync(feedUrl, ct);
        var doc = XDocument.Parse(xml);
        var entries = doc.Root?.Elements(AtomNs + "entry");
        if (entries == null) return null;

        foreach (var entry in entries)
        {
            string? tag = null;
            string? link = entry.Element(AtomNs + "link")?.Attribute("href")?.Value;
            if (!string.IsNullOrEmpty(link))
            {
                int idx = link.IndexOf("/releases/tag/", StringComparison.Ordinal);
                if (idx >= 0) tag = link[(idx + "/releases/tag/".Length)..].Split('?', '#')[0];
            }
            if (string.IsNullOrEmpty(tag))
            {
                string id = entry.Element(AtomNs + "id")?.Value ?? "";
                int slash = id.LastIndexOf('/');
                if (slash >= 0) tag = id[(slash + 1)..];
            }
            if (string.IsNullOrEmpty(tag) || !TryParseTag(tag, out var ver, out bool pre, out string versionString)) continue;
            if (channel != "preview" && pre) continue;

            string htmlUrl = $"{RepoUrl}/releases/tag/{Uri.EscapeDataString(tag)}";
            string body = HtmlToText(entry.Element(AtomNs + "content")?.Value ?? "");
            if (body.Length > 3000) body = body[..3000] + "…";

            string assetUrl = $"{RepoUrl}/releases/download/{Uri.EscapeDataString(tag)}/NVPanel-{versionString}-win-x64-portable.zip";
            bool hasAsset = await UrlExistsAsync(assetUrl, ct);

            return new UpdateInfo(
                ver,
                versionString,
                tag,
                entry.Element(AtomNs + "title")?.Value ?? ("NV Panel " + tag),
                body,
                htmlUrl,
                hasAsset ? assetUrl : null,
                0,
                pre);
        }
        return null;
    }

    private static string HtmlToText(string html)
    {
        if (string.IsNullOrEmpty(html)) return "";
        string text = Regex.Replace(html, "<br\\s*/?>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "</(p|h[1-6]|li|tr|div)>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", "");
        text = WebUtility.HtmlDecode(text);
        text = Regex.Replace(text, "[ \t]+\n", "\n");
        text = Regex.Replace(text, "\n{3,}", "\n\n");
        return text.Trim();
    }

    private static async Task<bool> UrlExistsAsync(string url, CancellationToken ct)
    {
        try
        {
            using var http = CreateClient(TimeSpan.FromSeconds(10), acceptJson: false);
            using var req = new HttpRequestMessage(HttpMethod.Head, url);
            using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            return resp.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public static async Task DownloadAsync(string url, string destPath, IProgress<double>? progress, CancellationToken ct = default)
    {
        using var http = CreateClient(Timeout.InfiniteTimeSpan, acceptJson: false);
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? 0;
        await using var input = await resp.Content.ReadAsStreamAsync(ct);
        await using var output = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        var buffer = new byte[81920];
        long done = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            done += read;
            if (total > 0) progress?.Report((double)done / total);
        }
    }

    // ---------- update cache, prefetch, SHA256 ----------

    public static string UpdatesDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NVPanel", "updates");
    public static string CacheDir => Path.Combine(UpdatesDir, "cache");

    public static string GetCacheZipPath(UpdateInfo info) => Path.Combine(CacheDir, $"NVPanel-{info.VersionString}-win-x64-portable.zip");
    public static string GetShaPath(string zipPath) => zipPath + ".sha256";

    public static string ComputeSha256(string path)
    {
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
    }

    public static bool IsCacheValid(UpdateInfo info)
    {
        try
        {
            string zip = GetCacheZipPath(info);
            string shaPath = GetShaPath(zip);
            if (!File.Exists(zip) || !File.Exists(shaPath)) return false;
            string expected = File.ReadAllText(shaPath).Trim();
            if (expected.Length != 64) return false;
            return string.Equals(expected, ComputeSha256(zip), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public static string? GetCachedPath(UpdateInfo info) => IsCacheValid(info) ? GetCacheZipPath(info) : null;

    private static readonly object PrefetchSync = new();
    private static Task<string?>? _prefetchTask;
    private static string? _prefetchVersion;

    public static bool IsPrefetching(UpdateInfo info)
    {
        lock (PrefetchSync)
            return _prefetchTask != null && !_prefetchTask.IsCompleted && _prefetchVersion == info.VersionString;
    }

    public static void StartPrefetch(UpdateInfo info)
    {
        if (info.PortableAssetUrl == null || IsCacheValid(info)) return;
        lock (PrefetchSync)
        {
            if (_prefetchTask != null && !_prefetchTask.IsCompleted && _prefetchVersion == info.VersionString) return;
            _prefetchVersion = info.VersionString;
            _prefetchTask = Task.Run(async () =>
            {
                try { return await DownloadToCacheAsync(info, null, CancellationToken.None); }
                catch { return null; }
            });
        }
    }

    public static async Task<string?> WaitForPrefetchAsync(UpdateInfo info)
    {
        Task<string?>? task;
        lock (PrefetchSync)
            task = _prefetchVersion == info.VersionString ? _prefetchTask : null;
        if (task == null) return null;
        try { return await task; }
        catch { return null; }
    }

    /// <summary>Downloads SHA256SUMS.txt from the release page and returns the published SHA-256 for the given asset, or null if unavailable.</summary>
    public static async Task<string?> FetchPublishedSha256Async(string tag, string assetFileName, CancellationToken ct = default)
    {
        try
        {
            string url = $"{RepoUrl}/releases/download/{Uri.EscapeDataString(tag)}/SHA256SUMS.txt";
            using var http = CreateClient(TimeSpan.FromSeconds(15), acceptJson: false);
            string text = await http.GetStringAsync(url, ct);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                var m = Regex.Match(line, @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                if (!m.Success) continue;
                if (string.Equals(m.Groups[2].Value.Trim(), assetFileName, StringComparison.OrdinalIgnoreCase))
                    return m.Groups[1].Value.ToLowerInvariant();
            }
        }
        catch { }
        return null;
    }

    public static async Task<string> DownloadToCacheAsync(UpdateInfo info, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(info.PortableAssetUrl))
            throw new InvalidOperationException(Loc.T("This release has no portable package; opening the release page."));
        Directory.CreateDirectory(CacheDir);
        string zip = GetCacheZipPath(info);
        if (IsCacheValid(info))
        {
            progress?.Report(1);
            return zip;
        }
        string part = zip + ".part";
        try
        {
            await DownloadAsync(info.PortableAssetUrl, part, progress, ct);
            string sha = ComputeSha256(part);
            // Compare against the SHA256SUMS.txt published with the GitHub Release (not just our own hash).
            string? published = await FetchPublishedSha256Async(info.TagName, Path.GetFileName(zip), ct);
            if (published == null)
                throw new InvalidOperationException(Loc.T("Could not fetch SHA256SUMS.txt from the release page; update cancelled."));
            if (!string.Equals(published, sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Loc.F("Update package SHA256 does not match the published checksum (expected {0}, got {1})", published, sha));
            if (File.Exists(zip)) File.Delete(zip);
            File.Move(part, zip);
            File.WriteAllText(GetShaPath(zip), sha);
        }
        catch
        {
            try { if (File.Exists(part)) File.Delete(part); } catch { }
            throw;
        }
        progress?.Report(1);
        return zip;
    }

    public static async Task<string> EnsureCachedAsync(UpdateInfo info, IProgress<double>? progress, Action? onWaitingForPrefetch = null, CancellationToken ct = default)
    {
        if (IsCacheValid(info))
        {
            progress?.Report(1);
            return GetCacheZipPath(info);
        }
        if (IsPrefetching(info))
        {
            onWaitingForPrefetch?.Invoke();
            string? prefetched = await WaitForPrefetchAsync(info);
            if (!string.IsNullOrEmpty(prefetched) && File.Exists(prefetched) && IsCacheValid(info))
            {
                progress?.Report(1);
                return prefetched;
            }
        }
        return await DownloadToCacheAsync(info, progress, ct);
    }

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
