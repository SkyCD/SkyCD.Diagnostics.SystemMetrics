namespace SkyCD.Diagnostics.SystemMetrics;

public sealed class CpuLoadChangedEventArgs(double? fraction) : EventArgs
{
    public double? Fraction { get; } = fraction;
}
