using System.Diagnostics;
using SkyCD.Diagnostics.SystemMetrics.Platform;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Collects system-wide readings on a background worker.</summary>
public sealed class SystemMetricsSource : IAsyncDisposable
{
    private readonly PeriodicTimer timer;
    private readonly Task sampling;
    private SystemMetricsSample? latestSample;
    private int disposed;

    /// <summary>Raised when CPU load changes. Null indicates a previously available reading is unavailable.</summary>
    public event EventHandler<double?>? CpuLoadChanged;

    /// <summary>Raised when used or total memory changes.</summary>
    public event EventHandler<MemoryUsage>? MemoryUsageChanged;

    /// <summary>The latest reading, or null until the first sampling interval has elapsed.</summary>
    public SystemMetricsSample? LatestSample => Volatile.Read(ref latestSample);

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
            UpdateSample(reader.ReadSample());
        }
    }

    internal void UpdateSample(SystemMetricsSample sample)
    {
        var previous = LatestSample;
        Volatile.Write(ref latestSample, sample);

        if (sample.CpuLoad != previous?.CpuLoad)
        {
            Publish(CpuLoadChanged, sample.CpuLoad);
        }

        if (sample.Memory != (previous?.Memory ?? default))
        {
            Publish(MemoryUsageChanged, sample.Memory);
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
