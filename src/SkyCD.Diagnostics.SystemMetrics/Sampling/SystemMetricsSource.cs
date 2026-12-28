using System.Diagnostics;
using SkyCD.Diagnostics.SystemMetrics.Platform;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
    private CpuLoad? latestCpuLoad;
    private MemoryUsage? latestMemoryUsage;
    private DiskActivity? latestDiskActivity;
    private int disposed;

    /// <summary>Raised when CPU load changes. A null fraction indicates an unavailable reading.</summary>
    public event EventHandler<CpuLoadChangedEventArgs>? CpuLoadChanged;

    /// <summary>Raised when the system-wide disk read or write rate changes.</summary>
    public event EventHandler<DiskActivityChangedEventArgs>? DiskActivityChanged;

    /// <summary>Raised when a complete memory reading becomes available or changes.</summary>
    public event EventHandler<MemoryUsageChangedEventArgs>? MemoryUsageChanged;

    public CpuLoad? LatestCpuLoad => Volatile.Read(ref latestCpuLoad);

    public DiskActivity? LatestDiskActivity => Volatile.Read(ref latestDiskActivity);

    /// <summary>The latest complete memory reading, or null when unavailable.</summary>
    public MemoryUsage? LatestMemoryUsage => Volatile.Read(ref latestMemoryUsage);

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

    internal void UpdateReadings(CpuLoad cpu, MemoryUsage? memory, DiskActivity disk)
    {
        var previousCpu = LatestCpuLoad;
        var previousMemory = LatestMemoryUsage;
        var previousDisk = LatestDiskActivity;

        Volatile.Write(ref latestCpuLoad, cpu);
        Volatile.Write(ref latestMemoryUsage, memory);
        Volatile.Write(ref latestDiskActivity, disk);

        if (cpu.Fraction != previousCpu?.Fraction)
        {
            Publish(CpuLoadChanged, new CpuLoadChangedEventArgs(cpu));
        }

        if (memory is not null && memory != previousMemory)
        {
            Publish(MemoryUsageChanged, new MemoryUsageChangedEventArgs(memory));
        }

        if (disk.ReadBytesPerSecond != previousDisk?.ReadBytesPerSecond ||
            disk.WriteBytesPerSecond != previousDisk?.WriteBytesPerSecond)
        {
            Publish(DiskActivityChanged, new DiskActivityChangedEventArgs(disk));
        }
    }

    private async Task SamplePeriodicallyAsync()
    {
        using var reader = new PerformanceStatisticsReader();
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            UpdateReadings(reader.ReadCpuLoad(), reader.ReadMemoryUsage(), reader.ReadDiskActivity());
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
