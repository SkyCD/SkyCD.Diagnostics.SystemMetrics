using PerformanceStatistics;

namespace SkyCD.Diagnostics.SystemMetrics.Platform;

internal sealed class PerformanceStatisticsReader : IDisposable
{
    private const double BytesPerMegabyte = 1024 * 1024;

    private readonly IPerformanceStatistics? provider = PerformanceStatisticsFactory.IsPlatformSupported
        ? PerformanceStatisticsFactory.Create()
        : null;

    public void Dispose() => provider?.Dispose();

    internal double? ReadCpuLoad() => ToCpuLoad(provider?.System.CpuUtilizationPercent);

    internal (double? ReadBytesPerSecond, double? WriteBytesPerSecond) ReadDiskActivity()
    {
        var counters = provider?.System;
        return (counters?.TotalDiskReadBytesPerSecond, counters?.TotalDiskWriteBytesPerSecond);
    }

    internal (long TotalBytes, long FreeBytes)? ReadDiskSpace()
    {
        var counters = provider?.System;
        var total = ToBytes(counters?.TotalDiskSizeMegabytes);
        var free = ToBytes(counters?.TotalDiskFreeMegabytes);
        return total is > 0 && free is { } freeBytes && freeBytes <= total.Value
            ? (total.Value, freeBytes)
            : null;
    }

    internal (long UsedBytes, long TotalBytes)? ReadMemoryUsage()
    {
        var counters = provider?.System;
        var total = ToBytes(counters?.MemoryTotalMegabytes);
        var used = ToBytes(counters?.MemoryUsedMegabytes);
        return total is > 0 && used is { } usedBytes && usedBytes <= total.Value
            ? (usedBytes, total.Value)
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
