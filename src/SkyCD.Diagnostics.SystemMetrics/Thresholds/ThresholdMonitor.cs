namespace SkyCD.Diagnostics.SystemMetrics.Thresholds;

internal sealed class ThresholdMonitor
{
    private readonly SystemMetricThresholds thresholds;
    private readonly Action<ThresholdCrossedEventArgs> publish;
    private bool cpuAtOrAbove;
    private bool memoryAtOrAbove;
    private bool spaceAtOrAbove;
    private bool readAtOrAbove;
    private bool writeAtOrAbove;

    internal ThresholdMonitor(SystemMetricThresholds thresholds, Action<ThresholdCrossedEventArgs> publish)
    {
        Validate(thresholds.CpuLoad, 1, nameof(thresholds.CpuLoad));
        Validate(thresholds.MemoryUsedFraction, 1, nameof(thresholds.MemoryUsedFraction));
        Validate(thresholds.DiskUsedFraction, 1, nameof(thresholds.DiskUsedFraction));
        Validate(thresholds.DiskReadBytesPerSecond, double.MaxValue, nameof(thresholds.DiskReadBytesPerSecond));
        Validate(thresholds.DiskWriteBytesPerSecond, double.MaxValue, nameof(thresholds.DiskWriteBytesPerSecond));
        this.thresholds = thresholds;
        this.publish = publish;
    }

    internal bool RequiresDiskSpace => thresholds.DiskUsedFraction.HasValue;

    internal void Update(
        double? cpu,
        (long UsedBytes, long TotalBytes)? memory,
        (double? ReadBytesPerSecond, double? WriteBytesPerSecond) disk,
        (long TotalBytes, long FreeBytes)? space)
    {
        Check(SystemMetric.CpuLoad, thresholds.CpuLoad, cpu, ref cpuAtOrAbove);
        Check(SystemMetric.MemoryUsedFraction, thresholds.MemoryUsedFraction,
            memory is { TotalBytes: > 0 } ram ? (double)ram.UsedBytes / ram.TotalBytes : null, ref memoryAtOrAbove);
        Check(SystemMetric.DiskUsedFraction, thresholds.DiskUsedFraction,
            space is { TotalBytes: > 0 } storage ? (double)(storage.TotalBytes - storage.FreeBytes) / storage.TotalBytes : null, ref spaceAtOrAbove);
        Check(SystemMetric.DiskReadBytesPerSecond, thresholds.DiskReadBytesPerSecond, disk.ReadBytesPerSecond, ref readAtOrAbove);
        Check(SystemMetric.DiskWriteBytesPerSecond, thresholds.DiskWriteBytesPerSecond, disk.WriteBytesPerSecond, ref writeAtOrAbove);
    }

    private void Check(SystemMetric metric, double? threshold, double? value, ref bool wasAtOrAbove)
    {
        if (threshold is not { } limit || value is not { } reading || !double.IsFinite(reading))
        {
            return;
        }

        var isAtOrAbove = reading >= limit;
        if (isAtOrAbove != wasAtOrAbove)
        {
            wasAtOrAbove = isAtOrAbove;
            publish(new ThresholdCrossedEventArgs(metric, limit, reading, isAtOrAbove));
        }
    }

    private static void Validate(double? threshold, double maximum, string name)
    {
        if (threshold is { } value && (!double.IsFinite(value) || value < 0 || value > maximum))
        {
            throw new ArgumentOutOfRangeException(name, value, $"Threshold must be between 0 and {maximum}.");
        }
    }
}
