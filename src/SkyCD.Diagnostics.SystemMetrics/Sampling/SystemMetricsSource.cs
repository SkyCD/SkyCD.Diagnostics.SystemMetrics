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
    private double? cpuLoad;
    private (double? ReadBytesPerSecond, double? WriteBytesPerSecond) diskActivity;
    private (long TotalBytes, long FreeBytes)? diskSpace;
    private (long UsedBytes, long TotalBytes)? memoryUsage;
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

    private double? CpuLoad
    {
        set
        {
            if (Nullable.Equals(cpuLoad, value))
            {
                return;
            }

            cpuLoad = value;
            if (CpuLoadChanged is { } handlers)
            {
                Publish(handlers, new CpuLoadChangedEventArgs(value));
            }
        }
    }

    private (double? ReadBytesPerSecond, double? WriteBytesPerSecond) DiskActivity
    {
        set
        {
            if (diskActivity.Equals(value))
            {
                return;
            }

            diskActivity = value;
            if (DiskActivityChanged is { } handlers)
            {
                Publish(handlers, new DiskActivityChangedEventArgs(value.ReadBytesPerSecond, value.WriteBytesPerSecond));
            }
        }
    }

    private (long TotalBytes, long FreeBytes)? DiskSpace
    {
        set
        {
            if (diskSpace == value)
            {
                return;
            }

            diskSpace = value;
            if (value is { } space && DiskSpaceChanged is { } handlers)
            {
                Publish(handlers, new DiskSpaceChangedEventArgs(space.TotalBytes, space.FreeBytes));
            }
        }
    }

    private (long UsedBytes, long TotalBytes)? MemoryUsage
    {
        set
        {
            if (memoryUsage == value)
            {
                return;
            }

            memoryUsage = value;
            if (value is { } memory && MemoryUsageChanged is { } handlers)
            {
                Publish(handlers, new MemoryUsageChangedEventArgs(memory.UsedBytes, memory.TotalBytes));
            }
        }
    }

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
        double? cpu,
        (long UsedBytes, long TotalBytes)? memory,
        (double? ReadBytesPerSecond, double? WriteBytesPerSecond) disk,
        (long TotalBytes, long FreeBytes)? space)
    {
        CpuLoad = cpu;
        MemoryUsage = memory;
        DiskActivity = disk;
        DiskSpace = space;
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
