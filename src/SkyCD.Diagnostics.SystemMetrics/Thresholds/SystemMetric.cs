namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Metrics supported by threshold notifications.</summary>
public enum SystemMetric
{
    CpuLoad,
    MemoryUsedFraction,
    DiskUsedFraction,
    DiskReadBytesPerSecond,
    DiskWriteBytesPerSecond
}
