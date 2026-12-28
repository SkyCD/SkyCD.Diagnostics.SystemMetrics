namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>A single metric and the UTC time it was measured.</summary>
public sealed record MetricReading<T>(DateTimeOffset TimestampUtc, T Value);
