namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>System-wide CPU load from 0 to 1. Null indicates an unavailable reading.</summary>
public sealed record CpuLoad(DateTimeOffset TimestampUtc, double? Fraction);
