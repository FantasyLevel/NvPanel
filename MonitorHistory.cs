using NvPanel.Core;

namespace NvPanel;

public sealed record MonitorSample(
    DateTime Time,
    int TemperatureC,
    double GpuUtilization,
    double MemoryControllerUtilization,
    double VideoUtilization,
    double BusUtilization,
    int MemoryUsedMB,
    int MemoryTotalMB,
    int SharedMemoryMB,
    int CoreClockMHz,
    int MemoryClockMHz,
    bool HasTemperature,
    bool HasUtilization,
    bool HasMemory,
    bool HasClocks);

/// <summary>Rolling 1-minute GPU telemetry history shared by the Monitor page (survives page rebuilds).</summary>
public static class MonitorHistory
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    private static readonly List<MonitorSample> Samples = new();
    private static readonly object Sync = new();

    public static void Record(GpuTelemetry t)
    {
        var now = DateTime.UtcNow;
        lock (Sync)
        {
            if (Samples.Count > 0 && (now - Samples[^1].Time).TotalMilliseconds < 180) return;
            Samples.Add(new MonitorSample(
                now,
                t.TemperatureC,
                t.GpuUtilization,
                t.MemoryUtilization,
                t.VideoUtilization,
                t.BusUtilization,
                t.MemoryUsedMB,
                t.MemoryTotalMB,
                t.SharedMemoryMB,
                t.CoreClockMHz,
                t.MemoryClockMHz,
                t.HasTemperature,
                t.HasUtilization,
                t.HasMemory,
                t.HasClocks));
            var cutoff = now - Window;
            int remove = 0;
            while (remove < Samples.Count - 1 && Samples[remove].Time < cutoff) remove++;
            if (remove > 0) Samples.RemoveRange(0, remove);
        }
    }

    public static List<MonitorSample> Snapshot()
    {
        lock (Sync) return Samples.ToList();
    }

    public static void Clear()
    {
        lock (Sync) Samples.Clear();
    }
}
