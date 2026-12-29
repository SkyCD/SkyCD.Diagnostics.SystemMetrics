namespace SkyCD.Diagnostics.SystemMetrics.Thresholds;

internal sealed class ThresholdSubscriptions<TEventArgs>(double maximum) where TEventArgs : EventArgs
{
    private readonly object gate = new();
    private Subscription[] subscriptions = [];

    internal bool HasSubscribers => Volatile.Read(ref subscriptions).Length != 0;

    internal IDisposable Add(double threshold, EventHandler<TEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (!double.IsFinite(threshold) || threshold < 0 || threshold > maximum)
        {
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold, $"Threshold must be between 0 and {maximum}.");
        }

        var subscription = new Subscription(this, threshold, handler);
        lock (gate)
        {
            Volatile.Write(ref subscriptions, [.. subscriptions, subscription]);
        }

        return subscription;
    }

    internal void Update<TReading>(object sender, double? value, TReading reading, Func<TReading, TEventArgs> createArgs)
    {
        if (value is not { } current || !double.IsFinite(current))
        {
            return;
        }

        TEventArgs? args = null;
        foreach (var subscription in Volatile.Read(ref subscriptions))
        {
            if (subscription.CheckCrossing(current))
            {
                subscription.Handler(sender, args ??= createArgs(reading));
            }
        }
    }

    private void Remove(Subscription subscription)
    {
        lock (gate)
        {
            Volatile.Write(ref subscriptions, subscriptions.Where(item => item != subscription).ToArray());
        }
    }

    private sealed class Subscription(
        ThresholdSubscriptions<TEventArgs> subscriptions,
        double threshold,
        EventHandler<TEventArgs> handler) : IDisposable
    {
        private ThresholdSubscriptions<TEventArgs>? owner = subscriptions;
        private bool wasAtOrAbove;

        internal EventHandler<TEventArgs> Handler { get; } = handler;

        public void Dispose() => Interlocked.Exchange(ref owner, null)?.Remove(this);

        internal bool CheckCrossing(double value)
        {
            if (Volatile.Read(ref owner) is null)
            {
                return false;
            }

            var isAtOrAbove = value >= threshold;
            if (isAtOrAbove == wasAtOrAbove)
            {
                return false;
            }

            wasAtOrAbove = isAtOrAbove;
            return true;
        }
    }
}
