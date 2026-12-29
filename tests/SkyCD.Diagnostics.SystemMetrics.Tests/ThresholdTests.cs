namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class ThresholdTests
{
    [Fact]
    public async Task HandlersForTheSameMetricTrackTheirOwnThresholds()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var changes = new List<double?>();
        var lower = new List<double?>();
        var higher = new List<double?>();
        source.CpuLoadChanged += (_, e) => changes.Add(e.Fraction);
        using var lowerSubscription = source.SubscribeToCpuLoadThreshold(0.5, (_, e) => lower.Add(e.Fraction));
        using var higherSubscription = source.SubscribeToCpuLoadThreshold(0.75, (_, e) => higher.Add(e.Fraction));

        foreach (double? value in new double?[] { 0.25, 0.5, 0.6, 0.75, null, 0.6, 0.25 })
        {
            source.UpdateReadings(value, null, default, null);
        }

        Assert.Equal(new double?[] { 0.25, 0.5, 0.6, 0.75, null, 0.6, 0.25 }, changes);
        Assert.Equal(new double?[] { 0.5, 0.25 }, lower);
        Assert.Equal(new double?[] { 0.75, 0.6 }, higher);
    }

    [Fact]
    public async Task ThresholdHandlersReceiveTheNormalMetricEventArgs()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var memory = new List<long>();
        var space = new List<long>();
        var read = new List<(double?, double?)>();
        var write = new List<(double?, double?)>();
        using var memorySubscription = source.SubscribeToMemoryUsageThreshold(0.75, (_, e) => memory.Add(e.UsedBytes));
        using var spaceSubscription = source.SubscribeToDiskSpaceThreshold(0.75, (_, e) => space.Add(e.UsedBytes));
        using var readSubscription = source.SubscribeToDiskReadThreshold(1024, (_, e) =>
            read.Add((e.ReadBytesPerSecond, e.WriteBytesPerSecond)));
        using var writeSubscription = source.SubscribeToDiskWriteThreshold(2048, (_, e) =>
            write.Add((e.ReadBytesPerSecond, e.WriteBytesPerSecond)));

        source.UpdateReadings(null, (768, 1024), (1024, 1024), (1024, 256));
        source.UpdateReadings(null, null, default, null);
        source.UpdateReadings(null, (900, 1024), (2048, 2048), (1024, 124));
        source.UpdateReadings(null, (512, 1024), (512, 1024), (1024, 512));

        Assert.Equal(new long[] { 768, 512 }, memory);
        Assert.Equal(new long[] { 768, 512 }, space);
        Assert.Equal(new (double?, double?)[] { (1024, 1024), (512, 1024) }, read);
        Assert.Equal(new (double?, double?)[] { (2048, 2048), (512, 1024) }, write);
    }

    [Fact]
    public async Task DisposingARegistrationStopsOnlyThatHandler()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var changes = new List<double?>();
        EventHandler<CpuLoadChangedEventArgs> handler = (_, e) => changes.Add(e.Fraction);
        using var first = source.SubscribeToCpuLoadThreshold(0.5, handler);
        using var second = source.SubscribeToCpuLoadThreshold(0.75, handler);
        first.Dispose();

        source.UpdateReadings(0.6, null, default, null);
        source.UpdateReadings(0.8, null, default, null);

        Assert.Equal(0.8, Assert.Single(changes));
    }

    [Fact]
    public async Task RejectsThresholdsOutsideTheirUnits()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));

        Assert.Throws<ArgumentOutOfRangeException>(() => source.SubscribeToCpuLoadThreshold(75, (_, _) => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.SubscribeToDiskReadThreshold(-1, (_, _) => { }));
    }
}
