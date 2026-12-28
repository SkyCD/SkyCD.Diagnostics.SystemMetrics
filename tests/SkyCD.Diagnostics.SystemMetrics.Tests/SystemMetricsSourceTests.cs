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
        source.CpuLoadChanged += (_, load) => cpuChanges.Add(load.Fraction);
        source.MemoryUsageChanged += (_, usage) => memoryChanges.Add(usage);
        source.DiskActivityChanged += (_, activity) => diskChanges.Add(activity);

        var time = DateTimeOffset.UtcNow;
        var noMemory = new MemoryUsage(time, null, null);
        var memory = new MemoryUsage(time, 256, 1024);
        var moreMemory = new MemoryUsage(time, 512, 1024);
        var noDisk = new DiskActivity(time, null, null);
        var disk = new DiskActivity(time, 0, 2048);
        var quarter = new CpuLoad(time, 0.25);
        var half = new CpuLoad(time, 0.5);
        var unavailable = new CpuLoad(time, null);
        source.UpdateReadings(unavailable, noMemory, noDisk);
        source.UpdateReadings(quarter, memory, noDisk);
        source.UpdateReadings(quarter with { TimestampUtc = time.AddSeconds(1) }, memory, noDisk);
        Assert.Equal(time.AddSeconds(1), source.LatestCpuLoad!.TimestampUtc);
        source.UpdateReadings(half, memory, noDisk);
        source.UpdateReadings(half, moreMemory, noDisk);
        source.UpdateReadings(half, moreMemory, disk);
        source.UpdateReadings(half, moreMemory, disk with { TimestampUtc = time.AddSeconds(1) });
        source.UpdateReadings(unavailable, noMemory, noDisk);

        Assert.Equal(new double?[] { 0.25, 0.5, null }, cpuChanges);
        Assert.Equal(new[] { memory, moreMemory, noMemory }, memoryChanges);
        Assert.Equal(new[] { disk, noDisk }, diskChanges);
    }

    [Fact]
    public async Task SamplesCpuAndMemoryFromTheOperatingSystem()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMilliseconds(200));
        var cpuReceived = new TaskCompletionSource<double?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var memoryReceived = new TaskCompletionSource<MemoryUsage>(TaskCreationOptions.RunContinuationsAsynchronously);
        source.CpuLoadChanged += (_, load) => cpuReceived.TrySetResult(load.Fraction);
        source.MemoryUsageChanged += (_, usage) => memoryReceived.TrySetResult(usage);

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
        source.DiskActivityChanged += (_, activity) => received.TrySetResult(activity);

        var activity = await received.Task.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.InRange(activity.ReadBytesPerSecond!.Value, 0, double.MaxValue);
        Assert.InRange(activity.WriteBytesPerSecond!.Value, 0, double.MaxValue);
    }

    [Fact]
    public async Task UnsubscribedListenersDoNotReceiveLaterChanges()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var count = 0;
        void ObserveCpu(object? sender, CpuLoad reading) => count++;

        source.CpuLoadChanged += ObserveCpu;
        var time = DateTimeOffset.UtcNow;
        var memory = new MemoryUsage(time, null, null);
        var disk = new DiskActivity(time, null, null);
        source.UpdateReadings(new CpuLoad(time, 0.25), memory, disk);
        source.CpuLoadChanged -= ObserveCpu;
        source.UpdateReadings(new CpuLoad(time, 0.5), memory, disk);

        Assert.Equal(1, count);
    }
}
