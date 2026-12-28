namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Physical memory in bytes. Null indicates an unavailable reading.</summary>
public sealed record MemoryUsage(long? UsedBytes, long? TotalBytes);
