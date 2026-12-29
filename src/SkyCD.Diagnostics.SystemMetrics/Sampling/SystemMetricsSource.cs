using SkyCD.Diagnostics.SystemMetrics.Platform;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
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

    /// <summary>CPU load thresholds as fractions from 0 to 1.</summary>
    public ThresholdSubscriptions<CpuLoadChangedEventArgs> CpuLoadThresholds { get; } = new(1);

    /// <summary>Disk read rate thresholds in bytes per second.</summary>
    public ThresholdSubscriptions<DiskActivityChangedEventArgs> DiskReadThresholds { get; } = new(double.MaxValue);

    /// <summary>Used disk space thresholds as fractions from 0 to 1.</summary>
    public ThresholdSubscriptions<DiskSpaceChangedEventArgs> DiskSpaceThresholds { get; } = new(1);

    /// <summary>Disk write rate thresholds in bytes per second.</summary>
    public ThresholdSubscriptions<DiskActivityChangedEventArgs> DiskWriteThresholds { get; } = new(double.MaxValue);

    /// <summary>Used memory thresholds as fractions from 0 to 1.</summary>
    public ThresholdSubscriptions<MemoryUsageChangedEventArgs> MemoryUsageThresholds { get; } = new(1);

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
        CpuLoadThresholds.Update(cpu, cpu, static value => new CpuLoadChangedEventArgs(value));
        DiskReadThresholds.Update(disk.ReadBytesPerSecond, disk, static value =>
            new DiskActivityChangedEventArgs(value.ReadBytesPerSecond, value.WriteBytesPerSecond));
        DiskWriteThresholds.Update(disk.WriteBytesPerSecond, disk, static value =>
            new DiskActivityChangedEventArgs(value.ReadBytesPerSecond, value.WriteBytesPerSecond));

        if (memory is { TotalBytes: > 0 } ram)
        {
            MemoryUsageThresholds.Update((double)ram.UsedBytes / ram.TotalBytes, ram, static value =>
                new MemoryUsageChangedEventArgs(value.UsedBytes, value.TotalBytes));
        }

        if (space is { TotalBytes: > 0 } storage)
        {
            var usedFraction = (double)(storage.TotalBytes - storage.FreeBytes) / storage.TotalBytes;
            DiskSpaceThresholds.Update(usedFraction, storage, static value =>
                new DiskSpaceChangedEventArgs(value.TotalBytes, value.FreeBytes));
        }
    }

    private async Task SamplePeriodicallyAsync()
    {
        using var reader = new PerformanceStatisticsReader();
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            UpdateReadings(reader.ReadCpuLoad(), reader.ReadMemoryUsage(), reader.ReadDiskActivity(),
                DiskSpaceChanged is not null || DiskSpaceThresholds.HasThresholds
                    ? reader.ReadDiskSpace()
                    : null);
        }
    }
}
