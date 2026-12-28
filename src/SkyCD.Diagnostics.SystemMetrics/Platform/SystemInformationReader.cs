namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Reads machine information on demand, independently of live sampling.</summary>
public static class SystemInformationReader
{
    public static SystemInformationSnapshot Read()
    {
        using var reader = new Platform.PerformanceStatisticsReader();
        return reader.ReadSystemInformation();
    }

    public static async Task<SystemInformationSnapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await Task.Run(Read, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return snapshot;
    }
}
