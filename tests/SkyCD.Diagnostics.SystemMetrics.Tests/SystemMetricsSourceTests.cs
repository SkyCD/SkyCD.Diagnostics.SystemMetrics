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
        source.UpdateReadings(unavailable, null, noDisk, null);
        source.UpdateReadings(quarter, memory, noDisk, null);
        source.UpdateReadings(new CpuLoadChangedEventArgs(0.25), new MemoryUsageChangedEventArgs(256, 1024), new DiskActivityChangedEventArgs(null, null), null);
        source.UpdateReadings(half, memory, noDisk, null);
        source.UpdateReadings(half, moreMemory, noDisk, null);
        source.UpdateReadings(half, moreMemory, disk, null);
        source.UpdateReadings(half, moreMemory, new DiskActivityChangedEventArgs(0, 2048), null);
        source.UpdateReadings(unavailable, null, noDisk, null);

        Assert.Equal(new double?[] { 0.25, 0.5, null }, cpuChanges);
        Assert.Equal(new[] { memory, moreMemory }, memoryChanges);
        Assert.Equal(new[] { disk, noDisk }, diskChanges);

        source.UpdateReadings(unavailable, moreMemory, noDisk, null);

        Assert.Equal(new[] { memory, moreMemory, moreMemory }, memoryChanges);
    }

    [Fact]
    public async Task PublishesOnlyCompleteDiskSpaceChanges()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var changes = new List<DiskSpaceChangedEventArgs>();
        source.DiskSpaceChanged += (_, space) => changes.Add(space);
        var cpu = new CpuLoadChangedEventArgs(null);
        var disk = new DiskActivityChangedEventArgs(null, null);
        var initial = new DiskSpaceChangedEventArgs(1024, 512);
        var freeChanged = new DiskSpaceChangedEventArgs(1024, 256);
        var capacityChanged = new DiskSpaceChangedEventArgs(2048, 256);

        source.UpdateReadings(cpu, null, disk, null);
        source.UpdateReadings(cpu, null, disk, initial);
        source.UpdateReadings(cpu, null, disk, new DiskSpaceChangedEventArgs(1024, 512));
        source.UpdateReadings(cpu, null, disk, freeChanged);
        source.UpdateReadings(cpu, null, disk, capacityChanged);
        source.UpdateReadings(cpu, null, disk, null);
        source.UpdateReadings(cpu, null, disk, capacityChanged);

        Assert.Equal(new[] { initial, freeChanged, capacityChanged, capacityChanged }, changes);
        Assert.Equal(1792, capacityChanged.UsedBytes);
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
        source.UpdateReadings(new CpuLoadChangedEventArgs(0.25), null, disk, null);
        source.CpuLoadChanged -= ObserveCpu;
        source.UpdateReadings(new CpuLoadChangedEventArgs(0.5), null, disk, null);

        Assert.Equal(1, count);
    }
}
