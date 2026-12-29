using SkyCD.Diagnostics.SystemMetrics.Platform;
using SkyCD.Diagnostics.SystemMetrics.Thresholds;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
    private readonly ThresholdSubscriptions<CpuLoadChangedEventArgs> cpuThresholds = new(1);
    private readonly ThresholdSubscriptions<DiskActivityChangedEventArgs> diskReadThresholds = new(double.MaxValue);
    private readonly ThresholdSubscriptions<DiskActivityChangedEventArgs> diskWriteThresholds = new(double.MaxValue);
    private readonly ThresholdSubscriptions<DiskSpaceChangedEventArgs> diskSpaceThresholds = new(1);
    private readonly ThresholdSubscriptions<MemoryUsageChangedEventArgs> memoryThresholds = new(1);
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

    private double? CpuLoad
    {
        set
        {
            if (Nullable.Equals(cpuLoad, value))
            {
                return;
            }

            cpuLoad = value;
            CpuLoadChanged?.Invoke(this, new CpuLoadChangedEventArgs(value));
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
            DiskActivityChanged?.Invoke(this, new DiskActivityChangedEventArgs(value.ReadBytesPerSecond, value.WriteBytesPerSecond));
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
            if (value is { } space)
            {
                DiskSpaceChanged?.Invoke(this, new DiskSpaceChangedEventArgs(space.TotalBytes, space.FreeBytes));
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
            if (value is { } memory)
            {
                MemoryUsageChanged?.Invoke(this, new MemoryUsageChangedEventArgs(memory.UsedBytes, memory.TotalBytes));
            }
        }
    }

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

    /// <summary>Subscribes to CPU load crossings at a fraction from 0 to 1.</summary>
    public IDisposable SubscribeToCpuLoadThreshold(double threshold, EventHandler<CpuLoadChangedEventArgs> handler) =>
        Subscribe(cpuThresholds, threshold, handler);

    /// <summary>Subscribes to disk read rate crossings in bytes per second.</summary>
    public IDisposable SubscribeToDiskReadThreshold(double threshold, EventHandler<DiskActivityChangedEventArgs> handler) =>
        Subscribe(diskReadThresholds, threshold, handler);

    /// <summary>Subscribes to used disk space crossings at a fraction from 0 to 1.</summary>
    public IDisposable SubscribeToDiskSpaceThreshold(double threshold, EventHandler<DiskSpaceChangedEventArgs> handler) =>
        Subscribe(diskSpaceThresholds, threshold, handler);

    /// <summary>Subscribes to disk write rate crossings in bytes per second.</summary>
    public IDisposable SubscribeToDiskWriteThreshold(double threshold, EventHandler<DiskActivityChangedEventArgs> handler) =>
        Subscribe(diskWriteThresholds, threshold, handler);

    /// <summary>Subscribes to used memory crossings at a fraction from 0 to 1.</summary>
    public IDisposable SubscribeToMemoryUsageThreshold(double threshold, EventHandler<MemoryUsageChangedEventArgs> handler) =>
        Subscribe(memoryThresholds, threshold, handler);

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
        UpdateThresholds(cpu, memory, disk, space);
    }

    private void UpdateThresholds(
        double? cpu,
        (long UsedBytes, long TotalBytes)? memory,
        (double? ReadBytesPerSecond, double? WriteBytesPerSecond) disk,
        (long TotalBytes, long FreeBytes)? space)
    {
        cpuThresholds.Update(this, cpu, cpu, static value => new CpuLoadChangedEventArgs(value));
        diskReadThresholds.Update(this, disk.ReadBytesPerSecond, disk, static value =>
            new DiskActivityChangedEventArgs(value.ReadBytesPerSecond, value.WriteBytesPerSecond));
        diskWriteThresholds.Update(this, disk.WriteBytesPerSecond, disk, static value =>
            new DiskActivityChangedEventArgs(value.ReadBytesPerSecond, value.WriteBytesPerSecond));

        if (memory is { TotalBytes: > 0 } ram)
        {
            memoryThresholds.Update(this, (double)ram.UsedBytes / ram.TotalBytes, ram, static value =>
                new MemoryUsageChangedEventArgs(value.UsedBytes, value.TotalBytes));
        }

        if (space is { TotalBytes: > 0 } storage)
        {
            var usedFraction = (double)(storage.TotalBytes - storage.FreeBytes) / storage.TotalBytes;
            diskSpaceThresholds.Update(this, usedFraction, storage, static value =>
                new DiskSpaceChangedEventArgs(value.TotalBytes, value.FreeBytes));
        }
    }

    private async Task SamplePeriodicallyAsync()
    {
        using var reader = new PerformanceStatisticsReader();
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            UpdateReadings(reader.ReadCpuLoad(), reader.ReadMemoryUsage(), reader.ReadDiskActivity(),
                DiskSpaceChanged is not null || diskSpaceThresholds.HasSubscribers
                    ? reader.ReadDiskSpace()
                    : null);
        }
    }

    private IDisposable Subscribe<TEventArgs>(
        ThresholdSubscriptions<TEventArgs> subscriptions,
        double threshold,
        EventHandler<TEventArgs> handler) where TEventArgs : EventArgs
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        return subscriptions.Add(threshold, handler);
    }
}
