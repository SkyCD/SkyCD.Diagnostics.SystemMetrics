using System.Runtime.InteropServices;
using PerformanceStatistics;

namespace SkyCD.Diagnostics.SystemMetrics.Platform;

internal sealed class PerformanceStatisticsReader : IDisposable
{
    private const double BytesPerMegabyte = 1024 * 1024;

    private readonly IPerformanceStatistics? provider = PerformanceStatisticsFactory.IsPlatformSupported
        ? PerformanceStatisticsFactory.Create()
        : null;

    public void Dispose() => provider?.Dispose();

    internal SystemMetricsSample ReadSample()
    {
        var counters = provider?.System;
        return new SystemMetricsSample(
            DateTimeOffset.UtcNow,
            ToCpuLoad(counters?.CpuUtilizationPercent),
            new MemoryUsage(ToBytes(counters?.MemoryUsedMegabytes), ToBytes(counters?.MemoryTotalMegabytes)));
    }

    internal SystemInformationSnapshot ReadSystemInformation()
    {
        var info = provider?.SystemInfo;
        return new SystemInformationSnapshot(
            DateTimeOffset.UtcNow,
            RuntimeInformation.OSDescription,
            RuntimeInformation.OSArchitecture,
            info is { LogicalProcessors: > 0 } ? info.LogicalProcessors : Environment.ProcessorCount,
            string.IsNullOrWhiteSpace(info?.CpuModel) ? null : info.CpuModel);
    }

    private static long? ToBytes(double? megabytes) =>
        megabytes is >= 0 and < long.MaxValue / BytesPerMegabyte
            ? (long)(megabytes.Value * BytesPerMegabyte)
            : null;

    private static double? ToCpuLoad(double? percent) =>
        percent is { } value && double.IsFinite(value) ? Math.Clamp(value / 100, 0, 1) : null;
}
