namespace NvPanel.Core;

public sealed class NvApiException : Exception
{
    public int Status { get; }
    public NvApiException(string message, int status) : base($"{Loc.T(message)} (NVAPI {Loc.T("status")} {status})") { Status = status; }
}

public sealed record GpuInfo(
    string Name,
    uint DriverVersionNumber,
    string DriverVersion,
    string DriverBranch,
    string VbiosVersion,
    uint DeviceId,
    uint SubsystemId,
    uint RevisionId,
    uint ExternalDeviceId)
{
    /// <summary>Some drivers already return a name starting with "NVIDIA", older ones do not.</summary>
    public string DisplayName => Name.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) ? Name.Trim() : "NVIDIA " + Name.Trim();
}

public sealed record FanInfo(uint CoolerId, uint Rpm, int MinLevel, int MaxLevel, int Level);

public sealed class GpuTelemetry
{
    public int TemperatureC { get; set; }
    public int TemperatureMin { get; set; }
    public int TemperatureMax { get; set; } = 100;
    public bool HasTemperature { get; set; }

    public int MemoryUsedMB { get; set; }
    public int MemoryTotalMB { get; set; }
    public int SharedMemoryMB { get; set; }
    public bool HasMemory { get; set; }

    public double GpuUtilization { get; set; }
    public double MemoryUtilization { get; set; }
    public double VideoUtilization { get; set; }
    public double BusUtilization { get; set; }
    public bool HasUtilization { get; set; }

    public int CoreClockMHz { get; set; }
    public int MemoryClockMHz { get; set; }
    public int ProcessorClockMHz { get; set; }
    public int VideoClockMHz { get; set; }
    public bool HasClocks { get; set; }
    public bool HasVideoClock { get; set; }

    public bool HasFan { get; set; }
    public uint FanRpm { get; set; }
    public List<FanInfo> Fans { get; set; } = new();
    public int FanCount { get; set; }
    public int FanLevel { get; set; }
    public int FanMinLevel { get; set; }
    public int FanMaxLevel { get; set; } = 100;
    public bool CanControlFan { get; set; }
    public bool FanIsManual { get; set; }
    public string FanBackend { get; set; } = "";
}

public sealed class NvDisplayInfo
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public bool DvcAvailable { get; set; }
    public int DvcCurrent { get; set; }
    public int DvcMin { get; set; }
    public int DvcMax { get; set; } = 100;
    public int DvcDefault { get; set; } = 50;
}
