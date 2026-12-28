namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>A system-wide reading. Null values indicate unavailable metrics. CPU load ranges from 0 to 1.</summary>
public sealed record SystemMetricsSample(
    DateTimeOffset TimestampUtc,
    double? CpuLoad,
    long? UsedMemoryBytes,
    long? TotalMemoryBytes);
