namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Capacity and free space across local fixed drives. Null indicates an unavailable reading.</summary>
public readonly record struct DiskSpace(long? TotalBytes, long? FreeBytes)
{
    public long? UsedBytes => TotalBytes - FreeBytes;
}
