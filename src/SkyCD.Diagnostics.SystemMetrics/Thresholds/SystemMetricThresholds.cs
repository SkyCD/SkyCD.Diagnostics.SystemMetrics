namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Optional thresholds. CPU, memory, and disk usage are fractions from 0 to 1.</summary>
public sealed class SystemMetricThresholds
{
    public double? CpuLoad { get; init; }

    public double? MemoryUsedFraction { get; init; }

    public double? DiskUsedFraction { get; init; }

    public double? DiskReadBytesPerSecond { get; init; }

    public double? DiskWriteBytesPerSecond { get; init; }
}
