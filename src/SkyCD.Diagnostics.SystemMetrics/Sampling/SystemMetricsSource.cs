using System.Diagnostics;
using SkyCD.Diagnostics.SystemMetrics.Platform;
using SkyCD.Diagnostics.SystemMetrics.Thresholds;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
    private readonly ThresholdMonitor? thresholdMonitor;
    private CpuLoadChangedEventArgs? previousCpuLoad;
    private MemoryUsageChangedEventArgs? previousMemoryUsage;
    private DiskActivityChangedEventArgs? previousDiskActivity;
    private DiskSpaceChangedEventArgs? previousDiskSpace;
    private int disposed;

    /// <summary>Raised when CPU load changes. A null fraction indicates an unavailable reading.</summary>
    public event EventHandler<CpuLoadChangedEventArgs>? CpuLoadChanged;

    /// <summary>Raised when the system-wide disk read or write rate changes.</summary>
    public event EventHandler<DiskActivityChangedEventArgs>? DiskActivityChanged;

    /// <summary>Raised when a complete disk space reading becomes available or changes.</summary>
    public event EventHandler<DiskSpaceChangedEventArgs>? DiskSpaceChanged;

    /// <summary>Raised when a complete memory reading becomes available or changes.</summary>
    public event EventHandler<MemoryUsageChangedEventArgs>? MemoryUsageChanged;

    /// <summary>Raised when a configured threshold is reached or a reading falls below it.</summary>
    public event EventHandler<ThresholdCrossedEventArgs>? ThresholdCrossed;

    public SystemMetricsSource(TimeSpan interval) : this(interval, null)
    {
    }

    public SystemMetricsSource(TimeSpan interval, SystemMetricThresholds? thresholds)
    {
        thresholdMonitor = thresholds is null ? null : new ThresholdMonitor(thresholds, change => Publish(ThresholdCrossed, change));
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

    internal void UpdateReadings(
        CpuLoadChangedEventArgs cpu,
        MemoryUsageChangedEventArgs? memory,
        DiskActivityChangedEventArgs disk,
        DiskSpaceChangedEventArgs? space)
    {
        if (cpu.Fraction != previousCpuLoad?.Fraction)
        {
            Publish(CpuLoadChanged, cpu);
        }

        if (memory is not null &&
            (memory.UsedBytes != previousMemoryUsage?.UsedBytes || memory.TotalBytes != previousMemoryUsage?.TotalBytes))
        {
            Publish(MemoryUsageChanged, memory);
        }

        if (disk.ReadBytesPerSecond != previousDiskActivity?.ReadBytesPerSecond ||
            disk.WriteBytesPerSecond != previousDiskActivity?.WriteBytesPerSecond)
        {
            Publish(DiskActivityChanged, disk);
        }

        if (space is not null &&
            (space.TotalBytes != previousDiskSpace?.TotalBytes || space.FreeBytes != previousDiskSpace?.FreeBytes))
        {
            Publish(DiskSpaceChanged, space);
        }

        previousDiskSpace = space;
        previousCpuLoad = cpu;
        previousMemoryUsage = memory;
        previousDiskActivity = disk;
        thresholdMonitor?.Update(cpu, memory, disk, space);
    }

    private async Task SamplePeriodicallyAsync()
    {
        using var reader = new PerformanceStatisticsReader();
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            UpdateReadings(reader.ReadCpuLoad(), reader.ReadMemoryUsage(), reader.ReadDiskActivity(),
                DiskSpaceChanged is not null || thresholdMonitor?.RequiresDiskSpace == true
                    ? reader.ReadDiskSpace()
                    : null);
        }
    }

    private void Publish<T>(EventHandler<T>? handlers, T value) where T : EventArgs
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
