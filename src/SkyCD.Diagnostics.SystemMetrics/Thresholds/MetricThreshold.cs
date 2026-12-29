namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>A trigger value with a change event that carries the metric's usual event args.</summary>
public sealed class MetricThreshold<TEventArgs> where TEventArgs : EventArgs
{
    private bool detached;
    private bool wasAtOrAbove;

    /// <summary>Raised when the reading reaches this value or falls below it.</summary>
    public event EventHandler<TEventArgs>? Crossed;

    public double Value { get; }

    internal MetricThreshold(double value) => Value = value;

    internal void Detach() => Volatile.Write(ref detached, true);

    internal void Update<TReading>(double value, TReading reading, Func<TReading, TEventArgs> createArgs)
    {
        var isAtOrAbove = value >= Value;
        if (Volatile.Read(ref detached) || isAtOrAbove == wasAtOrAbove)
        {
            return;
        }

        wasAtOrAbove = isAtOrAbove;
        Crossed?.Invoke(this, createArgs(reading));
    }
}
