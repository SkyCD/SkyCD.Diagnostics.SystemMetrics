using System.Diagnostics;
using SkyCD.Diagnostics.SystemMetrics.Platform;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
    private CpuLoadChangedEventArgs? previousCpuLoad;
    private MemoryUsageChangedEventArgs? previousMemoryUsage;
    private DiskActivityChangedEventArgs? previousDiskActivity;
    private int disposed;

    /// <summary>Raised when CPU load changes. A null fraction indicates an unavailable reading.</summary>
    public event EventHandler<CpuLoadChangedEventArgs>? CpuLoadChanged;

    /// <summary>Raised when the system-wide disk read or write rate changes.</summary>
    public event EventHandler<DiskActivityChangedEventArgs>? DiskActivityChanged;

    /// <summary>Raised when a complete memory reading becomes available or changes.</summary>
    public event EventHandler<MemoryUsageChangedEventArgs>? MemoryUsageChanged;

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

    internal void UpdateReadings(CpuLoadChangedEventArgs cpu, MemoryUsageChangedEventArgs? memory, DiskActivityChangedEventArgs disk)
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

        previousCpuLoad = cpu;
        previousMemoryUsage = memory;
        previousDiskActivity = disk;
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
