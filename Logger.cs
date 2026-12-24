using System.Reflection;
using System.Text;

namespace NvPanel;

/// <summary>Central application version (from assembly metadata) and tiny file logger for diagnostics.</summary>
public static class AppVersion
{
    public static Version Numeric { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0));

    /// <summary>Display version such as "1.9.3a" (assembly informational version without build metadata).</summary>
    public static string Display { get; } = Resolve();

    private static string Resolve()
    {
        var info = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            string v = info.Split('+')[0].Trim();
            if (v.Length > 0) return v;
        }
        return $"{Numeric.Major}.{Numeric.Minor}.{Numeric.Build}";
    }

    public static Version Normalize(Version v) => new(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build));
}

public static class Logger
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private static readonly object Sync = new();
    private static readonly string LogDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NVPanel", "logs");

    public static string LogPath => Path.Combine(LogDir, "nvpanel.log");

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", ex == null ? message : $"{message}: {ex}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(LogDir);
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > MaxBytes)
                {
                    string old = LogPath + ".old";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(LogPath, old);
                }
                File.AppendAllText(LogPath,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}",
                    new UTF8Encoding(false));
            }
        }
        catch { /* logging must never break the app */ }
    }
}
