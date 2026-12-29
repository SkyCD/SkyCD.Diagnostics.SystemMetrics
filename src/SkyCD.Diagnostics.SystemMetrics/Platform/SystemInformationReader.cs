using System.Runtime.InteropServices;
using SkyCD.Diagnostics.SystemMetrics.Platform;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>Reads machine information on demand, independently of live sampling.</summary>
public static class SystemInformationReader
{
    public static int LogicalProcessorCount
    {
        get
        {
            using var reader = new PerformanceStatisticsReader();
            return reader.ReadLogicalProcessorCount();
        }
    }

    public static string OperatingSystem => RuntimeInformation.OSDescription;

    public static Architecture OperatingSystemArchitecture => RuntimeInformation.OSArchitecture;

    public static string? ProcessorModel
    {
        get
        {
            using var reader = new PerformanceStatisticsReader();
            return reader.ReadProcessorModel();
        }
    }
}
