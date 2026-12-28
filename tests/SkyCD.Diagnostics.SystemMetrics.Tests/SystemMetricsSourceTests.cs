namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class SystemMetricsSourceTests
{
    [Fact]
    public async Task PublishesOnlyTheMetricsThatChanged()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var cpuChanges = new List<double?>();
        var memoryChanges = new List<(long UsedBytes, long TotalBytes)>();
        var diskChanges = new List<(double? ReadBytesPerSecond, double? WriteBytesPerSecond)>();
        source.CpuLoadChanged += (_, load) => cpuChanges.Add(load.Fraction);
        source.MemoryUsageChanged += (_, usage) => memoryChanges.Add((usage.UsedBytes, usage.TotalBytes));
        source.DiskActivityChanged += (_, activity) => diskChanges.Add((activity.ReadBytesPerSecond, activity.WriteBytesPerSecond));

        var memory = (256L, 1024L);
        var moreMemory = (512L, 1024L);
        (double?, double?) disk = (0, 2048);
        source.UpdateReadings(null, null, default, null);
        source.UpdateReadings(0.25, memory, default, null);
        source.UpdateReadings(0.25, memory, default, null);
        source.UpdateReadings(0.5, memory, default, null);
        source.UpdateReadings(0.5, moreMemory, default, null);
        source.UpdateReadings(0.5, moreMemory, disk, null);
        source.UpdateReadings(0.5, moreMemory, disk, null);
        source.UpdateReadings(null, null, default, null);

        Assert.Equal(new double?[] { 0.25, 0.5, null }, cpuChanges);
        Assert.Equal(new[] { memory, moreMemory }, memoryChanges);
        Assert.Equal(new[] { disk, default }, diskChanges);

        source.UpdateReadings(null, moreMemory, default, null);

        Assert.Equal(new[] { memory, moreMemory, moreMemory }, memoryChanges);
    }

    [Fact]
    public async Task PublishesOnlyCompleteDiskSpaceChanges()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var changes = new List<DiskSpaceChangedEventArgs>();
        source.DiskSpaceChanged += (_, space) => changes.Add(space);
        var initial = (1024L, 512L);
        var freeChanged = (1024L, 256L);
        var capacityChanged = (2048L, 256L);

        source.UpdateReadings(null, null, default, null);
        source.UpdateReadings(null, null, default, initial);
        source.UpdateReadings(null, null, default, initial);
        source.UpdateReadings(null, null, default, freeChanged);
        source.UpdateReadings(null, null, default, capacityChanged);
        source.UpdateReadings(null, null, default, null);
        source.UpdateReadings(null, null, default, capacityChanged);

        Assert.Equal(new[] { initial, freeChanged, capacityChanged, capacityChanged },
            changes.Select(change => (change.TotalBytes, change.FreeBytes)));
        Assert.Equal(1792, changes[^1].UsedBytes);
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
        source.UpdateReadings(0.25, null, default, null);
        source.CpuLoadChanged -= ObserveCpu;
        source.UpdateReadings(0.5, null, default, null);

        Assert.Equal(1, count);
    }
}
