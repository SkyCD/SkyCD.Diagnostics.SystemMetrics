using System.Runtime.InteropServices;
using SkyCD.Diagnostics.SystemMetrics.Platform;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Reads machine information on demand, independently of live sampling.</summary>
public static class SystemInformationReader
{
    /// <summary>Returns null when capacity and free space cannot both be read.</summary>
    public static DiskSpace? ReadDiskSpace()
    {
        using var reader = new PerformanceStatisticsReader();
        return reader.ReadDiskSpace();
    }

    public static int ReadLogicalProcessorCount()
    {
        using var reader = new PerformanceStatisticsReader();
        return reader.ReadLogicalProcessorCount();
    }

    public static string ReadOperatingSystem() => RuntimeInformation.OSDescription;

    public static Architecture ReadOperatingSystemArchitecture() => RuntimeInformation.OSArchitecture;

    public static string? ReadProcessorModel()
    {
        using var reader = new PerformanceStatisticsReader();
        return reader.ReadProcessorModel();
    }
}
