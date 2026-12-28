namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class ThresholdTests
{
    [Fact]
    public async Task NotifiesAtTheLimitAndWhenReadingsDropBelowAcrossMissingSamples()
    {
        var thresholds = new SystemMetricThresholds
        {
            CpuLoad = 0.75,
            MemoryUsedFraction = 0.75,
            DiskUsedFraction = 0.75,
            DiskReadBytesPerSecond = 1024,
            DiskWriteBytesPerSecond = 2048
        };
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1), thresholds);
        var changes = new List<ThresholdCrossedEventArgs>();
        source.ThresholdCrossed += (_, change) => changes.Add(change);

        void SupplyReadings(double cpu, long memoryUsed, long diskUsed, double read, double write) =>
            source.UpdateReadings(new CpuLoadChangedEventArgs(cpu), new MemoryUsageChangedEventArgs(memoryUsed, 1024),
                new DiskActivityChangedEventArgs(read, write), new DiskSpaceChangedEventArgs(1024, 1024 - diskUsed));

        SupplyReadings(0.5, 512, 512, 1000, 1000);
        Assert.Empty(changes);

        SupplyReadings(0.75, 768, 768, 1024, 2048);
        SupplyReadings(0.9, 900, 900, 2000, 3000);
        source.UpdateReadings(new CpuLoadChangedEventArgs(null), null, new DiskActivityChangedEventArgs(null, null), null);

        Assert.Equal(Enum.GetValues<SystemMetric>(), changes.Select(change => change.Metric));
        Assert.All(changes, change =>
        {
            Assert.True(change.IsAtOrAbove);
            Assert.Equal(change.Threshold, change.Value);
        });

        SupplyReadings(0.5, 512, 512, 1000, 1000);

        Assert.Equal(Enum.GetValues<SystemMetric>(), changes.Skip(5).Select(change => change.Metric));
        Assert.All(changes.Skip(5), change =>
        {
            Assert.False(change.IsAtOrAbove);
            Assert.True(change.Value < change.Threshold);
        });
    }

    [Fact]
    public async Task FirstAvailableReadingAboveTheLimitTriggersAnEvent()
    {
        await using var source = new SystemMetricsSource(TimeSpan.FromMinutes(1),
            new SystemMetricThresholds { CpuLoad = 0.5 });
        var changes = new List<ThresholdCrossedEventArgs>();
        source.ThresholdCrossed += (_, change) => changes.Add(change);

        source.UpdateReadings(new CpuLoadChangedEventArgs(0.75), null, new DiskActivityChangedEventArgs(null, null), null);

        Assert.True(Assert.Single(changes).IsAtOrAbove);
    }

    [Fact]
    public void RejectsThresholdsOutsideTheirUnits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SystemMetricsSource(TimeSpan.FromSeconds(1), new SystemMetricThresholds { CpuLoad = 75 }));
    }
}
