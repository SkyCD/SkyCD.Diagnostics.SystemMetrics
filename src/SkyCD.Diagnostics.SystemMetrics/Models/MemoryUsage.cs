namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Physical memory in bytes. Null indicates an unavailable reading.</summary>
public readonly record struct MemoryUsage(long? UsedBytes, long? TotalBytes);
