namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>A reading reached its configured threshold or fell below it.</summary>
public sealed class ThresholdCrossedEventArgs(
    SystemMetric metric, double threshold, double value, bool isAtOrAbove) : EventArgs
{
    public SystemMetric Metric { get; } = metric;

    public double Threshold { get; } = threshold;

    public double Value { get; } = value;

    /// <summary>True when the reading reached the threshold. False when it fell below.</summary>
    public bool IsAtOrAbove { get; } = isAtOrAbove;
}
