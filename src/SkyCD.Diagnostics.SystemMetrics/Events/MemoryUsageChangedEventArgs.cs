namespace SkyCD.Diagnostics.SystemMetrics;

public sealed class MemoryUsageChangedEventArgs(MemoryUsage reading) : EventArgs
{
    public MemoryUsage Reading { get; } = reading ?? throw new ArgumentNullException(nameof(reading));
}
