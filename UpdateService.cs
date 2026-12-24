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
public static partial class UpdateService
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
        // Same numeric core: compare suffixes ("-" pre-release < stable < letter patch, e.g. 1.9.3 < 1.9.3a).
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
            // A trailing letter patch (e.g. 1.9.3a) stays on the stable channel.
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

}
