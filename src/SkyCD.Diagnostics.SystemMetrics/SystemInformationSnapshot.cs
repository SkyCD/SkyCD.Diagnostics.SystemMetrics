using System.Runtime.InteropServices;

namespace SkyCD.Diagnostics.SystemMetrics;

/// <summary>System information collected on request.</summary>
public sealed record SystemInformationSnapshot(
    DateTimeOffset TimestampUtc,
    string OperatingSystem,
    Architecture OperatingSystemArchitecture,
    int LogicalProcessorCount,
    string? ProcessorModel);
