namespace SkyCD.Diagnostics.SystemMetrics;

public sealed class MemoryUsageChangedEventArgs(long usedBytes, long totalBytes) : EventArgs
{
    public long UsedBytes { get; } = usedBytes;

    public long TotalBytes { get; } = totalBytes;
}
