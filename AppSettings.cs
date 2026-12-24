using System.Text.Json;
using System.Text.Json.Serialization;

namespace NvPanel;

/// <summary>User preferences for the panel itself (language and visible components), stored per Windows user.</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = "en-US"; // "en-US" (default) or "zh-CN"
    public string ThemeMode { get; set; } = "dark"; // "auto", "light" or "dark"
    public string AccentColor { get; set; } = "#76B900"; // "#RRGGBB"
    /// <summary>True: "Colorful" (blue/amber/purple category colours + green accent). False: monochrome UI using AccentColor only.</summary>
    public bool ColorfulPalette { get; set; } = true;
    /// <summary>"slow" = 2s, "normal" = 1s (default), "fast" = 0.5s.</summary>
    public string MonitoringSpeed { get; set; } = "normal";
    /// <summary>True after the user opts in to administrator mode; every launch re-elevates until revoked.</summary>
    public bool RunAsAdministrator { get; set; }
    /// <summary>False on first run: the setup wizard is shown once and then sets this to true.</summary>
    public bool SetupCompleted { get; set; }
    /// <summary>When true the app never checks GitHub for updates automatically.</summary>
    public bool UpdatesDisabled { get; set; }
    /// <summary>Version string (e.g. "1.8.0") the user chose to ignore for update prompts.</summary>
    public string IgnoredVersion { get; set; } = "";
    /// <summary>"stable" (default) or "preview" update channel.</summary>
    public string UpdateChannel { get; set; } = "stable";
    /// <summary>Whether the optional always-on-top desktop mini monitor bar is shown.</summary>
    public bool ShowMiniMonitor { get; set; }
    /// <summary>Experimental administrator-only Advanced Controls page (hidden by default).</summary>
    public bool AdvancedMenuEnabled { get; set; }
    public bool ShowOverviewStats { get; set; } = true;
    public bool ShowDisplayCard { get; set; } = true;
    public bool ShowQuickActions { get; set; } = true;
    public bool ShowDisplayPage { get; set; } = true;
    public bool Show3DPage { get; set; } = true;
    public bool ShowFanPage { get; set; } = true;
    public bool ShowDriverPage { get; set; } = true;

    [JsonIgnore] public bool IsEnglish => string.Equals(Language, "en-US", StringComparison.OrdinalIgnoreCase);

    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NVPanel");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");
    public static string SettingsFilePath => FilePath;

    public static AppSettings Current { get; private set; } = Load();

    public static event Action? LanguageChanged;
    public static event Action? VisibilityChanged;
    public static event Action? ThemeChanged;
    public static event Action? MonitoringChanged;
    public static event Action? UpdatesSettingChanged;
    public static event Action? MiniMonitorChanged;
    public static event Action? AdvancedMenuChanged;

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (loaded != null)
                {
                    if (loaded.Language != "en-US" && loaded.Language != "zh-CN") loaded.Language = "en-US";
                    if (loaded.ThemeMode != "auto" && loaded.ThemeMode != "light" && loaded.ThemeMode != "dark") loaded.ThemeMode = "dark";
                    if (loaded.MonitoringSpeed != "slow" && loaded.MonitoringSpeed != "normal" && loaded.MonitoringSpeed != "fast") loaded.MonitoringSpeed = "normal";
                    if (loaded.UpdateChannel != "stable" && loaded.UpdateChannel != "preview") loaded.UpdateChannel = "stable";
                    if (!ThemeManager.IsValidHexColor(loaded.AccentColor)) loaded.AccentColor = "#76B900";
                    return loaded;
                }
            }
        }
        catch { /* corrupt or unreadable file: use defaults */ }
        return new AppSettings();
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, FilePath, overwrite: true); // atomic replace: a crash never leaves a half-written settings.json
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to save settings", ex);
        }
    }

    public static void SetLanguage(string language)
    {
        language = language == "en-US" ? "en-US" : "zh-CN";
        if (Current.Language == language) return;
        Current.Language = language;
        Save();
        LanguageChanged?.Invoke();
    }

    /// <summary>Call after changing any Show* flag on <see cref="Current"/>.</summary>
    public static void NotifyVisibilityChanged()
    {
        Save();
        VisibilityChanged?.Invoke();
    }

    public static void SetThemeMode(string mode)
    {
        mode = mode == "auto" || mode == "light" ? mode : "dark";
        if (Current.ThemeMode == mode) return;
        Current.ThemeMode = mode;
        Save();
        ThemeChanged?.Invoke();
    }

    /// <summary>Selecting any colour swatch (including NVIDIA green) switches to a monochrome palette in that colour.</summary>
    public static void SetAccentColor(string hex)
    {
        if (!ThemeManager.IsValidHexColor(hex)) return;
        hex = hex.ToUpperInvariant();
        if (!Current.ColorfulPalette && string.Equals(Current.AccentColor, hex, StringComparison.OrdinalIgnoreCase)) return;
        Current.ColorfulPalette = false;
        Current.AccentColor = hex;
        Save();
        ThemeChanged?.Invoke();
    }

    /// <summary>Selects the "Colorful" palette: category colours (blue / amber / purple) with NVIDIA green accent.</summary>
    public static void SetColorfulPalette()
    {
        if (Current.ColorfulPalette && string.Equals(Current.AccentColor, "#76B900", StringComparison.OrdinalIgnoreCase)) return;
        Current.ColorfulPalette = true;
        Current.AccentColor = "#76B900";
        Save();
        ThemeChanged?.Invoke();
    }

    /// <summary>Re-applies the current theme without changing preferences (used when Auto follows a Windows theme change).</summary>
    public static void NotifyThemeChanged() => ThemeChanged?.Invoke();

    public static int GetMonitoringIntervalMs() => Current.MonitoringSpeed switch
    {
        "slow" => 2000,
        "fast" => 500,
        _ => 1000,
    };

    public static void SetMonitoringSpeed(string speed)
    {
        if (speed != "slow" && speed != "normal" && speed != "fast") return;
        if (Current.MonitoringSpeed == speed) return;
        Current.MonitoringSpeed = speed;
        Save();
        MonitoringChanged?.Invoke();
    }

    public static void SetRunAsAdministrator(bool value)
    {
        if (Current.RunAsAdministrator == value) return;
        Current.RunAsAdministrator = value;
        Save();
    }

    public static void SetUpdatesDisabled(bool value)
    {
        if (Current.UpdatesDisabled == value) return;
        Current.UpdatesDisabled = value;
        Save();
        UpdatesSettingChanged?.Invoke();
    }

    public static void SetIgnoredVersion(string version)
    {
        version = version.Trim().TrimStart('v', 'V');
        if (Current.IgnoredVersion == version) return;
        Current.IgnoredVersion = version;
        Save();
        UpdatesSettingChanged?.Invoke();
    }

    public static void SetUpdateChannel(string channel)
    {
        channel = channel == "preview" ? "preview" : "stable";
        if (Current.UpdateChannel == channel) return;
        Current.UpdateChannel = channel;
        Save();
        UpdatesSettingChanged?.Invoke();
    }

    public static void SetShowMiniMonitor(bool value)
    {
        if (Current.ShowMiniMonitor == value) return;
        Current.ShowMiniMonitor = value;
        Save();
        MiniMonitorChanged?.Invoke();
    }

    public static void SetAdvancedMenuEnabled(bool value)
    {
        if (Current.AdvancedMenuEnabled == value) return;
        Current.AdvancedMenuEnabled = value;
        Save();
        AdvancedMenuChanged?.Invoke();
    }

    /// <summary>Applies all first-run wizard choices, marks setup complete and saves.</summary>
    public static void CompleteSetup(string language, string themeMode, bool colorfulPalette, bool runAsAdministrator)
    {
        var cfg = Current;
        cfg.Language = language == "zh-CN" ? "zh-CN" : "en-US";
        cfg.ThemeMode = themeMode == "light" ? "light" : "dark";
        cfg.ColorfulPalette = colorfulPalette;
        cfg.AccentColor = "#76B900";
        cfg.RunAsAdministrator = runAsAdministrator;
        cfg.SetupCompleted = true;
        Save();
    }

    public static void ResetToDefaults()
    {
        Current = new AppSettings { SetupCompleted = true };
        Save();
        LanguageChanged?.Invoke();
        VisibilityChanged?.Invoke();
        ThemeChanged?.Invoke();
        MonitoringChanged?.Invoke();
        UpdatesSettingChanged?.Invoke();
        MiniMonitorChanged?.Invoke();
        AdvancedMenuChanged?.Invoke();
    }
}
