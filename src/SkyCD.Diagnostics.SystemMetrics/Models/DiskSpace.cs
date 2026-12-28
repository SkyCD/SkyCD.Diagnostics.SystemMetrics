namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Capacity and free space across local fixed drives.</summary>
public readonly record struct DiskSpace(long TotalBytes, long FreeBytes)
{
    public long UsedBytes => TotalBytes - FreeBytes;
}
