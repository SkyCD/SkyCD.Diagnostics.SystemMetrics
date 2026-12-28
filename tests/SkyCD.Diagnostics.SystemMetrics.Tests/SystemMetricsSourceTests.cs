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
    public async Task PublishesOnlyTheMetricsThatChanged()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var cpuChanges = new List<double?>();
        var memoryChanges = new List<MemoryUsage>();
        source.CpuLoadChanged += (_, load) => cpuChanges.Add(load);
        source.MemoryUsageChanged += (_, usage) => memoryChanges.Add(usage);

        var first = new SystemMetricsSample(DateTimeOffset.UtcNow, null, default);
        var available = new SystemMetricsSample(first.TimestampUtc.AddSeconds(1), 0.25, new MemoryUsage(256, 1024));
        var cpuChanged = available with { CpuLoad = 0.5 };
        var memoryChanged = cpuChanged with { Memory = new MemoryUsage(512, 1024) };
        source.UpdateSample(first);
        source.UpdateSample(available);
        source.UpdateSample(available with { TimestampUtc = available.TimestampUtc.AddSeconds(1) });
        source.UpdateSample(cpuChanged);
        source.UpdateSample(memoryChanged);
        source.UpdateSample(first);

        Assert.Equal(new double?[] { 0.25, 0.5, null }, cpuChanges);
        Assert.Equal(new[] { available.Memory, memoryChanged.Memory, default }, memoryChanges);
        Assert.Same(first, source.LatestSample);
    }

    [Fact]
    public async Task SamplesCpuAndMemoryFromTheOperatingSystem()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMilliseconds(200));
        var cpuReceived = new TaskCompletionSource<double?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var memoryReceived = new TaskCompletionSource<MemoryUsage>(TaskCreationOptions.RunContinuationsAsynchronously);
        source.CpuLoadChanged += (_, load) => cpuReceived.TrySetResult(load);
        source.MemoryUsageChanged += (_, usage) => memoryReceived.TrySetResult(usage);

        var cpu = await cpuReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));
        var memory = await memoryReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.InRange(cpu!.Value, 0, 1);
        Assert.True(memory.TotalBytes > 0);
        Assert.InRange(memory.UsedBytes!.Value, 0, memory.TotalBytes!.Value);

        await source.DisposeAsync();
        var finalSample = source.LatestSample;
        await Task.Delay(TimeSpan.FromMilliseconds(400));
        Assert.Same(finalSample, source.LatestSample);
    }

    [Fact]
    public async Task UnsubscribedListenersDoNotReceiveLaterChanges()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var count = 0;
        void ObserveCpu(object? sender, double? load) => count++;

        source.CpuLoadChanged += ObserveCpu;
        var sample = new SystemMetricsSample(DateTimeOffset.UtcNow, 0.25, default);
        source.UpdateSample(sample);
        source.CpuLoadChanged -= ObserveCpu;
        source.UpdateSample(sample with { CpuLoad = 0.5 });

        Assert.Equal(1, count);
    }
}
