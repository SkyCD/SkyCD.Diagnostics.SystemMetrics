using System.Diagnostics;
using System.Runtime.InteropServices;
using PerformanceStatistics;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
    private SystemMetricsSample? latestSample;
    private int disposed;

    public SystemMetricsSource(TimeSpan interval)
    {
        timer = new PeriodicTimer(interval);
        sampling = Task.Run(SamplePeriodicallyAsync);
    }

    /// <summary>Raised on the sampling worker after <see cref="LatestSample"/> is updated.</summary>
    public event EventHandler<SystemMetricsSample>? SamplePublished;

    /// <summary>Raised on a background thread for each completed information request.</summary>
    public event EventHandler<SystemInformationSnapshot>? SystemInformationPublished;

    /// <summary>The latest reading, or null until the first sampling interval has elapsed.</summary>
    public SystemMetricsSample? LatestSample => Volatile.Read(ref latestSample);

    public Task<SystemInformationSnapshot> RequestSystemInformationAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        return Task.Run(() =>
        {
            using var provider = CreateProvider();
            var info = provider?.SystemInfo;
            var snapshot = new SystemInformationSnapshot(
                DateTimeOffset.UtcNow,
                RuntimeInformation.OSDescription,
                RuntimeInformation.OSArchitecture,
                info is { LogicalProcessors: > 0 } ? info.LogicalProcessors : Environment.ProcessorCount,
                string.IsNullOrWhiteSpace(info?.CpuModel) ? null : info.CpuModel);
            cancellationToken.ThrowIfCancellationRequested();
            Publish(SystemInformationPublished, snapshot);
            return snapshot;
        }, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            timer.Dispose();
        }

        await sampling.ConfigureAwait(false);
    }

    private async Task SamplePeriodicallyAsync()
    {
        using var provider = CreateProvider();
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            var counters = provider?.System;
            var cpuPercent = counters?.CpuUtilizationPercent;
            var sample = new SystemMetricsSample(
                DateTimeOffset.UtcNow,
                cpuPercent is { } percent && double.IsFinite(percent)
                    ? Math.Clamp(percent / 100, 0, 1)
                    : null,
                ToBytes(counters?.MemoryUsedMegabytes),
                ToBytes(counters?.MemoryTotalMegabytes));
            Volatile.Write(ref latestSample, sample);
            Publish(SamplePublished, sample);
        }
    }

    private static IPerformanceStatistics? CreateProvider()
    {
        return PerformanceStatisticsFactory.IsPlatformSupported ? PerformanceStatisticsFactory.Create() : null;
    }

    private static long? ToBytes(double? megabytes) =>
        megabytes is >= 0 and < long.MaxValue / 1048576d ? (long)(megabytes.Value * 1048576) : null;

    private void Publish<T>(EventHandler<T>? handlers, T value)
    {
        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler<T> handler in handlers.GetInvocationList())
        {
            if (Volatile.Read(ref disposed) != 0)
            {
                return;
            }

            try
            {
                handler(this, value);
            }
            catch (Exception exception)
            {
                Trace.TraceError("System metrics subscriber failed: {0}", exception);
            }
        }
    }
}
