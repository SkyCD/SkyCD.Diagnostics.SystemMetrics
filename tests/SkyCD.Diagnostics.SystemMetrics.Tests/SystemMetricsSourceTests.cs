namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class SystemMetricsSourceTests
{
    [Fact]
    public async Task PublishesOnlyTheMetricsThatChanged()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var cpuChanges = new List<double?>();
        var memoryChanges = new List<MemoryUsageChangedEventArgs>();
        var diskChanges = new List<DiskActivityChangedEventArgs>();
        source.CpuLoadChanged += (_, load) => cpuChanges.Add(load.Fraction);
        source.MemoryUsageChanged += (_, usage) => memoryChanges.Add(usage);
        source.DiskActivityChanged += (_, activity) => diskChanges.Add(activity);

        var memory = new MemoryUsageChangedEventArgs(256, 1024);
        var moreMemory = new MemoryUsageChangedEventArgs(512, 1024);
        var noDisk = new DiskActivityChangedEventArgs(null, null);
        var disk = new DiskActivityChangedEventArgs(0, 2048);
        var quarter = new CpuLoadChangedEventArgs(0.25);
        var half = new CpuLoadChangedEventArgs(0.5);
        var unavailable = new CpuLoadChangedEventArgs(null);
        source.UpdateReadings(unavailable, null, noDisk);
        source.UpdateReadings(quarter, memory, noDisk);
        source.UpdateReadings(new CpuLoadChangedEventArgs(0.25), new MemoryUsageChangedEventArgs(256, 1024), new DiskActivityChangedEventArgs(null, null));
        source.UpdateReadings(half, memory, noDisk);
        source.UpdateReadings(half, moreMemory, noDisk);
        source.UpdateReadings(half, moreMemory, disk);
        source.UpdateReadings(half, moreMemory, new DiskActivityChangedEventArgs(0, 2048));
        source.UpdateReadings(unavailable, null, noDisk);

        Assert.Equal(new double?[] { 0.25, 0.5, null }, cpuChanges);
        Assert.Equal(new[] { memory, moreMemory }, memoryChanges);
        Assert.Equal(new[] { disk, noDisk }, diskChanges);

        source.UpdateReadings(unavailable, moreMemory, noDisk);

        Assert.Equal(new[] { memory, moreMemory, moreMemory }, memoryChanges);
    }

    [Fact]
    public async Task SamplesCpuAndMemoryFromTheOperatingSystem()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMilliseconds(200));
        var cpuReceived = new TaskCompletionSource<double?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var memoryReceived = new TaskCompletionSource<MemoryUsageChangedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        source.CpuLoadChanged += (_, load) => cpuReceived.TrySetResult(load.Fraction);
        source.MemoryUsageChanged += (_, usage) => memoryReceived.TrySetResult(usage);

        var cpu = await cpuReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));
        var memory = await memoryReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.InRange(cpu!.Value, 0, 1);
        Assert.True(memory.TotalBytes > 0);
        Assert.InRange(memory.UsedBytes, 0, memory.TotalBytes);

        await source.DisposeAsync();

    }

    [Fact]
    public async Task SamplesDiskActivityFromTheOperatingSystem()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMilliseconds(200));
        var received = new TaskCompletionSource<DiskActivityChangedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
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
        void ObserveCpu(object? sender, CpuLoadChangedEventArgs change) => count++;

        source.CpuLoadChanged += ObserveCpu;
        var disk = new DiskActivityChangedEventArgs(null, null);
        source.UpdateReadings(new CpuLoadChangedEventArgs(0.25), null, disk);
        source.CpuLoadChanged -= ObserveCpu;
        source.UpdateReadings(new CpuLoadChangedEventArgs(0.5), null, disk);

        Assert.Equal(1, count);
    }
}
