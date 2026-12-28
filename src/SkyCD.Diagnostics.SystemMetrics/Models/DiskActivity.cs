namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>System-wide disk throughput over the measurement interval. Null indicates an unavailable reading.</summary>
public sealed record DiskActivity(DateTimeOffset TimestampUtc, double? ReadBytesPerSecond, double? WriteBytesPerSecond);
