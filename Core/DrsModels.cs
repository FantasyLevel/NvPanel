namespace NvPanel.Core;

public sealed record DrsOption(string Label, uint Value);

public sealed class DrsSettingDef
{
    public required string Key { get; init; }
    public required string Group { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required uint Id { get; init; }
    public uint DefaultValue { get; init; }
    public Dictionary<uint, DrsOption> Options { get; init; } = new();
    public uint? CompanionId { get; init; }
    public Func<uint, uint>? PrimaryValue { get; init; }
    public Func<uint, uint?>? CompanionValue { get; init; }
    public Func<uint, uint, uint>? ReadValue { get; init; }
}

public sealed record DrsReadValue(uint Value, bool IsLocal);

public sealed class DrsProfileInfo
{
    public string Name { get; init; } = "";
    public bool IsPredefined { get; init; }
    public int AppCount { get; init; }
    public int SettingCount { get; init; }
    public List<string> Apps { get; init; } = new();
    public string DisplayApps => Apps.Count == 0 ? "—" : string.Join("  ·  ", Apps.Take(2).Select(Path.GetFileName)) + (Apps.Count > 2 ? $"  +{Apps.Count - 2}" : "");
    public string Subtitle => IsPredefined ? Loc.T("NVIDIA preset profile") + " · " + DisplayApps : Loc.T("Custom profile") + " · " + DisplayApps;
    public string SearchText => (Name + " " + string.Join(" ", Apps)).ToLowerInvariant();
}
