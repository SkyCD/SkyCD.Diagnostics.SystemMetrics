namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class SystemInformationReaderTests
{
    [Fact]
    public async Task ReadsSystemInformationOnDemand()
    {
        var result = await SystemInformationReader.ReadAsync().WaitAsync(TimeSpan.FromSeconds(15));

        Assert.False(string.IsNullOrWhiteSpace(result.OperatingSystem));
        Assert.True(result.LogicalProcessorCount > 0);
        Assert.NotEqual(default, result.TimestampUtc);
    }
}
