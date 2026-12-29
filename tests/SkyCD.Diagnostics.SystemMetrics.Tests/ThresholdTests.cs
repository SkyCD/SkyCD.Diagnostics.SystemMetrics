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
        var lowerThreshold = source.CpuLoadThresholds[0.5];
        object? eventSender = null;
        lowerThreshold.Crossed += (sender, e) =>
        {
            eventSender = sender;
            lower.Add(e.Fraction);
        };
        source.CpuLoadThresholds[0.75].Crossed += (_, e) => higher.Add(e.Fraction);

        foreach (double? value in new double?[] { 0.25, 0.5, 0.6, 0.75, null, 0.6, 0.25 })
        {
            source.UpdateReadings(value, null, default, null);
        }

        Assert.Equal(new double?[] { 0.25, 0.5, 0.6, 0.75, null, 0.6, 0.25 }, changes);
        Assert.Equal(new double?[] { 0.5, 0.25 }, lower);
        Assert.Same(lowerThreshold, eventSender);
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
        source.MemoryUsageThresholds[0.75].Crossed += (_, e) => memory.Add(e.UsedBytes);
        source.DiskSpaceThresholds[0.75].Crossed += (_, e) => space.Add(e.UsedBytes);
        source.DiskReadThresholds[1024].Crossed += (_, e) =>
            read.Add((e.ReadBytesPerSecond, e.WriteBytesPerSecond));
        source.DiskWriteThresholds[2048].Crossed += (_, e) =>
            write.Add((e.ReadBytesPerSecond, e.WriteBytesPerSecond));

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
    public async Task HandlersCanBeDetachedIndividuallyAndThresholdsCanBeRemoved()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));
        var changes = new List<double?>();
        var removed = new List<double?>();
        EventHandler<CpuLoadChangedEventArgs> handler = (_, e) => changes.Add(e.Fraction);
        EventHandler<CpuLoadChangedEventArgs> detached = (_, e) => removed.Add(e.Fraction);
        var lower = source.CpuLoadThresholds[0.5];
        lower.Crossed += handler;
        lower.Crossed += detached;
        source.CpuLoadThresholds[0.75].Crossed += detached;

        Assert.Same(lower, source.CpuLoadThresholds[0.5]);
        Assert.Equal(2, source.CpuLoadThresholds.Count);
        Assert.Equal(new[] { 0.5, 0.75 }, source.CpuLoadThresholds.Select(threshold => threshold.Value));
        using var snapshot = source.CpuLoadThresholds.GetEnumerator();
        lower.Crossed -= detached;
        Assert.True(source.CpuLoadThresholds.Remove(0.75));
        Assert.Same(lower, Assert.Single(source.CpuLoadThresholds));
        Assert.True(snapshot.MoveNext());
        Assert.Same(lower, snapshot.Current);
        Assert.True(snapshot.MoveNext());
        Assert.Equal(0.75, snapshot.Current.Value);
        Assert.False(snapshot.MoveNext());

        source.UpdateReadings(0.6, null, default, null);
        source.UpdateReadings(0.8, null, default, null);

        Assert.Equal(0.6, Assert.Single(changes));
        Assert.Empty(removed);
    }

    [Fact]
    public async Task RejectsThresholdsOutsideTheirUnits()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1));

        Assert.Throws<ArgumentOutOfRangeException>(() => source.CpuLoadThresholds[75]);
        Assert.Throws<ArgumentOutOfRangeException>(() => source.DiskReadThresholds[-1]);
    }
}
