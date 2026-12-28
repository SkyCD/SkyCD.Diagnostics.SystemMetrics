using PerformanceStatistics;

namespace SkyCD.Diagnostics.SystemMetrics.Platform;

internal sealed class PerformanceStatisticsReader : IDisposable
{
    private const double BytesPerMegabyte = 1024 * 1024;

    private readonly IPerformanceStatistics? provider = PerformanceStatisticsFactory.IsPlatformSupported
        ? PerformanceStatisticsFactory.Create()
        : null;

    public void Dispose() => provider?.Dispose();

    internal DiskSpace ReadDiskSpace()
    {
        var counters = provider?.System;
        return new DiskSpace(ToBytes(counters?.TotalDiskSizeMegabytes), ToBytes(counters?.TotalDiskFreeMegabytes));
    }

    internal CpuLoad ReadCpuLoad()
    {
        var fraction = ToCpuLoad(provider?.System.CpuUtilizationPercent);
        return new CpuLoad(DateTimeOffset.UtcNow, fraction);
    }

    internal DiskActivity ReadDiskActivity()
    {
        var counters = provider?.System;
        return new DiskActivity(DateTimeOffset.UtcNow, counters?.TotalDiskReadBytesPerSecond,
            counters?.TotalDiskWriteBytesPerSecond);
    }

    internal MemoryUsage ReadMemoryUsage()
    {
        var counters = provider?.System;
        return new MemoryUsage(DateTimeOffset.UtcNow, ToBytes(counters?.MemoryUsedMegabytes),
            ToBytes(counters?.MemoryTotalMegabytes));
    }

    internal int ReadLogicalProcessorCount()
    {
        var count = provider?.SystemInfo.LogicalProcessors;
        return count is > 0 ? count.Value : Environment.ProcessorCount;
    }

    internal string? ReadProcessorModel()
    {
        var model = provider?.SystemInfo.CpuModel;
        return string.IsNullOrWhiteSpace(model) ? null : model;
    }

    private static long? ToBytes(double? megabytes) =>
        megabytes is >= 0 and < long.MaxValue / BytesPerMegabyte
            ? (long)(megabytes.Value * BytesPerMegabyte)
            : null;

    private static double? ToCpuLoad(double? percent) =>
        percent is { } value && double.IsFinite(value) ? Math.Clamp(value / 100, 0, 1) : null;
}
