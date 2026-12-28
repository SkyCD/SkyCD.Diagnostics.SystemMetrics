namespace SkyCD.Diagnostics.SystemMetrics;

public sealed class CpuLoadChangedEventArgs(CpuLoad reading) : EventArgs
{
    public CpuLoad Reading { get; } = reading ?? throw new ArgumentNullException(nameof(reading));
}
