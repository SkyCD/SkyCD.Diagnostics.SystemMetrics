namespace SkyCD.Diagnostics.SystemMetrics;

public sealed class DiskActivityChangedEventArgs(double? readBytesPerSecond, double? writeBytesPerSecond) : EventArgs
{
    public double? ReadBytesPerSecond { get; } = readBytesPerSecond;

    public double? WriteBytesPerSecond { get; } = writeBytesPerSecond;
}
