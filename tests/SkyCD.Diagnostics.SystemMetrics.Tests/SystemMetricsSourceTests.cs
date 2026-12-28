namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class SystemMetricsSourceTests
{
    [Fact]
    public async Task LatestSampleIsInitiallyEmpty()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));

        Assert.Null(source.LatestSample);
    }

    [Fact]
    public async Task PublishesUsableSamplesAndCanUnsubscribe()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMilliseconds(200));
        var latest = new TaskCompletionSource<SystemMetricsSample>(TaskCreationOptions.RunContinuationsAsynchronously);
        var unsubscribed = 0;
        var cpuReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void FirstSample(object? sender, SystemMetricsSample sample)
        {
            source.SamplePublished -= FirstSample;
            Interlocked.Increment(ref unsubscribed);
            if (ReferenceEquals(sample, source.LatestSample))
            {
                latest.TrySetResult(sample);
            }
        }

        source.SamplePublished += FirstSample;
        source.SamplePublished += (_, sample) =>
        {
            if (sample.CpuLoad is >= 0 and <= 1)
            {
                cpuReceived.TrySetResult();
            }
        };

        var sample = await latest.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await cpuReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.NotEqual(default, sample.TimestampUtc);
        Assert.True(sample.TotalMemoryBytes > 0);
        Assert.InRange(sample.UsedMemoryBytes!.Value, 0, sample.TotalMemoryBytes!.Value);

        var later = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        source.SamplePublished += (_, _) => later.TrySetResult();
        await later.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await source.DisposeAsync();

        Assert.Equal(1, Volatile.Read(ref unsubscribed));
        var finalSample = source.LatestSample;
        await Task.Delay(TimeSpan.FromMilliseconds(400));
        Assert.Same(finalSample, source.LatestSample);
    }

    [Fact]
    public async Task PublishesRequestedSystemInformation()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        SystemInformationSnapshot? published = null;
        source.SystemInformationPublished += (_, value) => published = value;

        var result = await source.RequestSystemInformationAsync().WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Same(result, published);
        Assert.False(string.IsNullOrWhiteSpace(result.OperatingSystem));
        Assert.True(result.LogicalProcessorCount > 0);
        Assert.NotEqual(default, result.TimestampUtc);
    }
}
