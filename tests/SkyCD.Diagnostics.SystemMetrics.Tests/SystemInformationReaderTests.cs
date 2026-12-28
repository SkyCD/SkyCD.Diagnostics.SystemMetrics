namespace SkyCD.Diagnostics.SystemMetrics.Tests;

public sealed class SystemInformationReaderTests
{
    [Fact]
    public void ReadsMachineInformationIndependently()
    {
        Assert.False(string.IsNullOrWhiteSpace(SystemInformationReader.ReadOperatingSystem()));
        Assert.True(SystemInformationReader.ReadLogicalProcessorCount() > 0);
    }
}
