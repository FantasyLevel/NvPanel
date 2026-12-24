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
}
