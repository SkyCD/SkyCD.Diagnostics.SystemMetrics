using System.Diagnostics;
using SkyCD.Diagnostics.SystemMetrics.Platform;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
    private MetricReading<double?>? latestCpuLoad;
    private MetricReading<MemoryUsage>? latestMemoryUsage;
    private MetricReading<DiskActivity>? latestDiskActivity;
    private int disposed;

    /// <summary>Raised when CPU load changes. Null indicates a previously available reading is unavailable.</summary>
    public event EventHandler<MetricReading<double?>>? CpuLoadChanged;

    /// <summary>Raised when the system-wide disk read or write rate changes.</summary>
    public event EventHandler<MetricReading<DiskActivity>>? DiskActivityChanged;

    /// <summary>Raised when used or total memory changes.</summary>
    public event EventHandler<MetricReading<MemoryUsage>>? MemoryUsageChanged;

    public MetricReading<double?>? LatestCpuLoad => Volatile.Read(ref latestCpuLoad);

    public MetricReading<DiskActivity>? LatestDiskActivity => Volatile.Read(ref latestDiskActivity);

    public MetricReading<MemoryUsage>? LatestMemoryUsage => Volatile.Read(ref latestMemoryUsage);

    public SystemMetricsSource(TimeSpan interval)
    {
        timer = new PeriodicTimer(interval);
        sampling = Task.Run(SamplePeriodicallyAsync);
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
        using var reader = new PerformanceStatisticsReader();
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            var (cpuLoad, memory, disk) = reader.ReadMetrics();
            UpdateReadings(DateTimeOffset.UtcNow, cpuLoad, memory, disk);
        }
    }

    internal void UpdateReadings(DateTimeOffset timestampUtc, double? cpuLoad, MemoryUsage memory, DiskActivity disk)
    {
        UpdateReading(ref latestCpuLoad, CpuLoadChanged, new MetricReading<double?>(timestampUtc, cpuLoad));
        UpdateReading(ref latestMemoryUsage, MemoryUsageChanged, new MetricReading<MemoryUsage>(timestampUtc, memory));
        UpdateReading(ref latestDiskActivity, DiskActivityChanged, new MetricReading<DiskActivity>(timestampUtc, disk));
    }

    private void UpdateReading<T>(ref MetricReading<T>? latest, EventHandler<MetricReading<T>>? handlers, MetricReading<T> current)
    {
        var previous = Volatile.Read(ref latest);
        Volatile.Write(ref latest, current);

        var previousValue = previous is null ? default : previous.Value;
        if (!EqualityComparer<T>.Default.Equals(previousValue, current.Value))
        {
            Publish(handlers, current);
        }
    }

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
