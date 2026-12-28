namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class SystemMetricsSourceTests
{
    [Fact]
    public async Task LatestReadingsAreInitiallyEmpty()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));

        Assert.Null(source.LatestCpuLoad);
        Assert.Null(source.LatestMemoryUsage);
        Assert.Null(source.LatestDiskActivity);
    }

    [Fact]
    public async Task PublishesOnlyTheMetricsThatChanged()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var cpuChanges = new List<double?>();
        var memoryChanges = new List<MemoryUsage>();
        var diskChanges = new List<DiskActivity>();
        source.CpuLoadChanged += (_, load) => cpuChanges.Add(load.Value);
        source.MemoryUsageChanged += (_, usage) => memoryChanges.Add(usage.Value);
        source.DiskActivityChanged += (_, activity) => diskChanges.Add(activity.Value);

        var time = DateTimeOffset.UtcNow;
        var memory = new MemoryUsage(256, 1024);
        var moreMemory = new MemoryUsage(512, 1024);
        var disk = new DiskActivity(0, 2048);
        source.UpdateReadings(time, null, default, default);
        source.UpdateReadings(time, 0.25, memory, default);
        source.UpdateReadings(time.AddSeconds(1), 0.25, memory, default);
        Assert.Equal(time.AddSeconds(1), source.LatestCpuLoad!.TimestampUtc);
        source.UpdateReadings(time, 0.5, memory, default);
        source.UpdateReadings(time, 0.5, moreMemory, default);
        source.UpdateReadings(time, 0.5, moreMemory, disk);
        source.UpdateReadings(time.AddSeconds(1), 0.5, moreMemory, disk);
        source.UpdateReadings(time, null, default, default);

        Assert.Equal(new double?[] { 0.25, 0.5, null }, cpuChanges);
        Assert.Equal(new[] { memory, moreMemory, default }, memoryChanges);
        Assert.Equal(new[] { disk, default }, diskChanges);
    }

    [Fact]
    public async Task SamplesCpuAndMemoryFromTheOperatingSystem()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMilliseconds(200));
        var cpuReceived = new TaskCompletionSource<double?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var memoryReceived = new TaskCompletionSource<MemoryUsage>(TaskCreationOptions.RunContinuationsAsynchronously);
        source.CpuLoadChanged += (_, load) => cpuReceived.TrySetResult(load.Value);
        source.MemoryUsageChanged += (_, usage) => memoryReceived.TrySetResult(usage.Value);

        var cpu = await cpuReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));
        var memory = await memoryReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.InRange(cpu!.Value, 0, 1);
        Assert.True(memory.TotalBytes > 0);
        Assert.InRange(memory.UsedBytes!.Value, 0, memory.TotalBytes!.Value);

        await source.DisposeAsync();
        var finalSample = source.LatestCpuLoad;
        await Task.Delay(TimeSpan.FromMilliseconds(400));
        Assert.Same(finalSample, source.LatestCpuLoad);
    }

    [Fact]
    public async Task SamplesDiskActivityFromTheOperatingSystem()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMilliseconds(200));
        var received = new TaskCompletionSource<DiskActivity>(TaskCreationOptions.RunContinuationsAsynchronously);
        source.DiskActivityChanged += (_, activity) => received.TrySetResult(activity.Value);

        var activity = await received.Task.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.InRange(activity.ReadBytesPerSecond!.Value, 0, double.MaxValue);
        Assert.InRange(activity.WriteBytesPerSecond!.Value, 0, double.MaxValue);
    }

    [Fact]
    public async Task UnsubscribedListenersDoNotReceiveLaterChanges()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var count = 0;
        void ObserveCpu(object? sender, MetricReading<double?> reading) => count++;

        source.CpuLoadChanged += ObserveCpu;
        source.UpdateReadings(DateTimeOffset.UtcNow, 0.25, default, default);
        source.CpuLoadChanged -= ObserveCpu;
        source.UpdateReadings(DateTimeOffset.UtcNow, 0.5, default, default);

        Assert.Equal(1, count);
    }
}
