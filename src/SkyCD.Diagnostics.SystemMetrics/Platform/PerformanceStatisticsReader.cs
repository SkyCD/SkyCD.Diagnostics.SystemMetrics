using PerformanceStatistics;

namespace SkyCD.Diagnostics.SystemMetrics.Platform;

internal sealed class PerformanceStatisticsReader : IDisposable
{
    private const double BytesPerMegabyte = 1024 * 1024;

    private readonly IPerformanceStatistics? provider = PerformanceStatisticsFactory.IsPlatformSupported
        ? PerformanceStatisticsFactory.Create()
        : null;

    public void Dispose() => provider?.Dispose();

    internal CpuLoadChangedEventArgs ReadCpuLoad()
    {
        var fraction = ToCpuLoad(provider?.System.CpuUtilizationPercent);
        return new CpuLoadChangedEventArgs(fraction);
    }

    internal DiskActivityChangedEventArgs ReadDiskActivity()
    {
        var counters = provider?.System;
        return new DiskActivityChangedEventArgs(counters?.TotalDiskReadBytesPerSecond,
            counters?.TotalDiskWriteBytesPerSecond);
    }

    internal DiskSpaceChangedEventArgs? ReadDiskSpace()
    {
        var counters = provider?.System;
        var total = ToBytes(counters?.TotalDiskSizeMegabytes);
        var free = ToBytes(counters?.TotalDiskFreeMegabytes);
        return total is > 0 && free is { } freeBytes && freeBytes <= total.Value
            ? new DiskSpaceChangedEventArgs(total.Value, freeBytes)
            : null;
    }

    internal MemoryUsageChangedEventArgs? ReadMemoryUsage()
    {
        var counters = provider?.System;
        var total = ToBytes(counters?.MemoryTotalMegabytes);
        var used = ToBytes(counters?.MemoryUsedMegabytes);
        return total is > 0 && used is { } usedBytes && usedBytes <= total.Value
            ? new MemoryUsageChangedEventArgs(usedBytes, total.Value)
            : null;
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
