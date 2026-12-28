namespace SkyCD.Diagnostics.SystemMetrics;

public sealed class DiskActivityChangedEventArgs(DiskActivity reading) : EventArgs
{
    public DiskActivity Reading { get; } = reading ?? throw new ArgumentNullException(nameof(reading));
}
