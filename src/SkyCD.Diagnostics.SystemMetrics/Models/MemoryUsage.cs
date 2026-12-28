namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Physical memory in bytes.</summary>
public sealed record MemoryUsage(long UsedBytes, long TotalBytes);
