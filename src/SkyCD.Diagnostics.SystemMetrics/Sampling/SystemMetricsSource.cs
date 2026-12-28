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

    /// <summary>Raised on the sampling worker after <see cref="LatestSample"/> is updated.</summary>
    public event EventHandler<SystemMetricsSample>? SamplePublished;

    /// <summary>Raised on a background thread for each completed information request.</summary>
    public event EventHandler<SystemInformationSnapshot>? SystemInformationPublished;

    /// <summary>The latest reading, or null until the first sampling interval has elapsed.</summary>
    public SystemMetricsSample? LatestSample => Volatile.Read(ref latestSample);

    public SystemMetricsSource(TimeSpan interval)
    {
        timer = new PeriodicTimer(interval);
        sampling = Task.Run(SamplePeriodicallyAsync);
    }

    public Task<SystemInformationSnapshot> RequestSystemInformationAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        return Task.Run(() =>
        {
            using var reader = new PerformanceStatisticsReader();
            var snapshot = reader.ReadSystemInformation();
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
        using var reader = new PerformanceStatisticsReader();
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            var sample = reader.ReadSample();
            Volatile.Write(ref latestSample, sample);
            Publish(SamplePublished, sample);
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
