namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Capacity and free space in bytes across local fixed drives.</summary>
public sealed class DiskSpaceChangedEventArgs(long totalBytes, long freeBytes) : EventArgs
{
    public long TotalBytes { get; } = totalBytes;

    public long FreeBytes { get; } = freeBytes;

    public long UsedBytes => TotalBytes - FreeBytes;
}
