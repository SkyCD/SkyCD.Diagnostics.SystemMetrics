namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>System-wide disk throughput over the measurement interval. Null indicates an unavailable reading.</summary>
public readonly record struct DiskActivity(double? ReadBytesPerSecond, double? WriteBytesPerSecond);
