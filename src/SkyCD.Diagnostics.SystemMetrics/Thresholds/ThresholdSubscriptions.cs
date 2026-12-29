using System.Collections;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>A collection of event sources keyed by the value that triggers a crossing.</summary>
public sealed class ThresholdSubscriptions<TEventArgs> : IReadOnlyCollection<MetricThreshold<TEventArgs>>
    where TEventArgs : EventArgs
{
    private readonly object gate = new();
    private readonly double maximum;
    private MetricThreshold<TEventArgs>[] thresholds = [];

    public int Count => Volatile.Read(ref thresholds).Length;

    /// <summary>Gets the threshold for this value, creating it if needed.</summary>
    public MetricThreshold<TEventArgs> this[double value]
    {
        get
        {
            if (!double.IsFinite(value) || value < 0 || value > maximum)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"Threshold must be between 0 and {maximum}.");
            }

            lock (gate)
            {
                foreach (var threshold in thresholds)
                {
                    if (threshold.Value == value)
                    {
                        return threshold;
                    }
                }

                var created = new MetricThreshold<TEventArgs>(value);
                Volatile.Write(ref thresholds, [.. thresholds, created]);
                return created;
            }
        }
    }

    internal bool HasThresholds => Count != 0;

    internal ThresholdSubscriptions(double maximum) => this.maximum = maximum;

    /// <summary>Enumerates the configured thresholds as they exist when enumeration starts.</summary>
    public IEnumerator<MetricThreshold<TEventArgs>> GetEnumerator() =>
        ((IEnumerable<MetricThreshold<TEventArgs>>)Volatile.Read(ref thresholds)).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Stops monitoring this value and detaches its threshold from the collection.</summary>
    public bool Remove(double value)
    {
        lock (gate)
        {
            var threshold = Array.Find(thresholds, item => item.Value == value);
            if (threshold is null)
            {
                return false;
            }

            threshold.Detach();
            Volatile.Write(ref thresholds, thresholds.Where(item => item != threshold).ToArray());
            return true;
        }
    }

    internal void Update<TReading>(double? value, TReading reading, Func<TReading, TEventArgs> createArgs)
    {
        if (value is not { } current || !double.IsFinite(current))
        {
            return;
        }

        foreach (var threshold in Volatile.Read(ref thresholds))
        {
            threshold.Update(current, reading, createArgs);
        }
    }
}
