# SkyCD.Diagnostics.SystemMetrics

A .NET 10 library for Windows, Linux, and macOS. It reports system-wide CPU and
physical memory use, live disk read and write rates, and disk space changes.
Machine information is available on request.

```csharp
using SkyCD.Diagnostics.SystemMetrics;

await using var metrics = new SystemMetricsSource(TimeSpan.FromSeconds(1));
metrics.CpuLoadChanged += (_, load) => Console.WriteLine(load.Fraction);
metrics.MemoryUsageChanged += (_, memory) => Console.WriteLine(memory.UsedBytes);
metrics.DiskActivityChanged += (_, activity) => Console.WriteLine(activity.ReadBytesPerSecond);
metrics.DiskSpaceChanged += (_, space) => Console.WriteLine(space.FreeBytes);
var os = SystemInformationReader.OperatingSystem;
```

Sampling starts after the configured interval. CPU load is a fraction from
0 to 1, memory is in bytes, and disk activity is measured in bytes per second
across disks. Each event fires only when its metric changes. Memory events
carry complete readings. Disk space events report capacity, used space, and
free space when all values are available. CPU load and disk activity may report null when
the operating system cannot provide a reading.

The read-only properties on `SystemInformationReader` read machine facts on
demand.

Handlers run on background threads. Dispatch UI updates to your UI thread,
keep handlers short, and unsubscribe when a listener closes. Dispose the
source asynchronously from outside its sampling callbacks to stop sampling.
An exception from a handler stops sampling and propagates when the source is
disposed.

The project packs independently with `dotnet pack src/SkyCD.Diagnostics.SystemMetrics -c Release`.

## Thresholds

```csharp
await using var metrics = new SystemMetricsSource(
    TimeSpan.FromSeconds(1),
    new SystemMetricThresholds { CpuLoad = 0.8, DiskUsedFraction = 0.9 });

metrics.ThresholdCrossed += (_, change) =>
    Console.WriteLine($"{change.Metric}: {change.Value} (limit {change.Threshold}, reached: {change.IsAtOrAbove})");
```

CPU, memory, and disk usage thresholds are fractions from 0 to 1. Disk read
and write thresholds are in bytes per second. A first available reading at
or above its limit fires an event. Further events fire only when the reading
crosses the limit in either direction. Unavailable readings do not change
the threshold state.

## Code layout

- [Sampling](src/SkyCD.Diagnostics.SystemMetrics/Sampling) runs the sampling
  loop and delivers change events.
- [Platform](src/SkyCD.Diagnostics.SystemMetrics/Platform) reads system data
  from PerformanceStatistics and converts it to the library's units.
- [Events](src/SkyCD.Diagnostics.SystemMetrics/Events) defines a dedicated
  `EventArgs` type for each live metric.
- [Thresholds](src/SkyCD.Diagnostics.SystemMetrics/Thresholds) validates
  settings and tracks threshold crossings independently for each metric.
- [Tests](tests/SkyCD.Diagnostics.SystemMetrics.Tests) exercise the public API
  against the operating system.
