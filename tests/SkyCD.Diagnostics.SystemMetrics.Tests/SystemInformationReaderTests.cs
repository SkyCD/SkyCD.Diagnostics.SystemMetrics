namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class SystemInformationReaderTests
{
    [Fact]
    public void ReadsMachineInformationIndependently()
    {
        Assert.False(string.IsNullOrWhiteSpace(SystemInformationReader.OperatingSystem));
        Assert.True(SystemInformationReader.LogicalProcessorCount > 0);
    }
}
