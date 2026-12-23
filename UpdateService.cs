using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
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
    long AssetSize);

/// <summary>Checks GitHub Releases for newer versions and downloads / applies the portable update package.</summary>
public static class UpdateService
{
    private const string RepoUrl = "https://github.com/FantasyLevel/NvPanel";
    private const string ReleasesAtomUrl = RepoUrl + "/releases.atom";

    public static Version CurrentVersion => Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0));
    public static string CurrentVersionString => Format(CurrentVersion);

    private static Version Normalize(Version v) => new(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build));

    private static string Format(Version v) => $"{v.Major}.{v.Minor}.{v.Build}";

    public static bool IsNewer(Version candidate, Version current) => Normalize(candidate).CompareTo(Normalize(current)) > 0;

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

    public static async Task<UpdateInfo?> GetLatestAsync(CancellationToken ct = default)
    {
        // Use the public Atom feed for releases instead of the REST API: unauthenticated API calls are limited
        // to 60/hour per IP, which is easy to hit behind shared NAT / proxies.
        using var http = CreateClient(TimeSpan.FromSeconds(15), acceptJson: false);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/atom+xml");
        // Cache-busting query avoids GitHub's edge cache serving a stale feed after a release is published or removed.
        string feedUrl = ReleasesAtomUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string xml = await http.GetStringAsync(feedUrl, ct);
        var doc = XDocument.Parse(xml);
        XNamespace ns = "http://www.w3.org/2005/Atom";
        var entry = doc.Root?.Elements(ns + "entry").FirstOrDefault();
        if (entry == null) return null;

        string? tag = null;
        string? link = entry.Element(ns + "link")?.Attribute("href")?.Value;
        if (!string.IsNullOrEmpty(link))
        {
            int idx = link.IndexOf("/releases/tag/", StringComparison.Ordinal);
            if (idx >= 0) tag = link[(idx + "/releases/tag/".Length)..].Split('?', '#')[0];
        }
        if (string.IsNullOrEmpty(tag))
        {
            string id = entry.Element(ns + "id")?.Value ?? "";
            int slash = id.LastIndexOf('/');
            if (slash >= 0) tag = id[(slash + 1)..];
        }
        if (string.IsNullOrEmpty(tag) || !Version.TryParse(tag.TrimStart('v', 'V'), out var ver)) return null;
        ver = Normalize(ver);

        string versionString = Format(ver);
        string htmlUrl = $"{RepoUrl}/releases/tag/{Uri.EscapeDataString(tag)}";
        string body = HtmlToText(entry.Element(ns + "content")?.Value ?? "");
        if (body.Length > 3000) body = body[..3000] + "…";

        string assetUrl = $"{RepoUrl}/releases/download/{Uri.EscapeDataString(tag)}/NVPanel-{versionString}-win-x64-portable.zip";
        bool hasAsset = await UrlExistsAsync(assetUrl, ct);

        return new UpdateInfo(
            ver,
            versionString,
            tag,
            entry.Element(ns + "title")?.Value ?? ("NV Panel " + tag),
            body,
            htmlUrl,
            hasAsset ? assetUrl : null,
            0);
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

    /// <summary>Starts a hidden PowerShell helper that waits for this process to exit, extracts the zip over the app folder and relaunches it.</summary>
    public static void StartApplyScript(string zipPath)
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) throw new InvalidOperationException(Loc.T("无法确定当前程序路径。"));
        string targetDir = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
        string workDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NVPanel", "updates");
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
""";
        File.WriteAllText(scriptPath, script, new System.Text.UTF8Encoding(false));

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
        psi.ArgumentList.Add("-pidToWait");
        psi.ArgumentList.Add(Environment.ProcessId.ToString());
        psi.ArgumentList.Add("-zip");
        psi.ArgumentList.Add(zipPath);
        psi.ArgumentList.Add("-target");
        psi.ArgumentList.Add(targetDir);
        psi.ArgumentList.Add("-exe");
        psi.ArgumentList.Add(exe);
        Process.Start(psi);
    }
}
