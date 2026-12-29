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
await using var metrics = new SystemMetricsSource(TimeSpan.FromSeconds(1));
const double limit = 0.8;
metrics.CpuLoadThresholds[limit].Crossed += (_, load) =>
    Console.WriteLine(load.Fraction >= limit ? "CPU reached the limit" : "CPU fell below the limit");
```

The collection key is the trigger value. The same key returns the same
threshold, which supports multiple handlers and is the event sender. Each
collection exposes `Count` and supports `foreach` over the configured thresholds. Handlers receive
the same event args as the corresponding change event. Use `-=` to detach a
handler or `Remove(value)` to stop monitoring that value entirely.

CPU, memory, and disk usage thresholds are fractions from 0 to 1. Disk read
and write thresholds are in bytes per second. A first available reading at
or above the limit calls the handler. Subsequent calls occur only when the
reading crosses the limit in either direction. Unavailable readings do not
change the threshold state.

## Code layout

- [Sampling](src/SkyCD.Diagnostics.SystemMetrics/Sampling) runs the sampling
  loop and delivers change events.
- [Platform](src/SkyCD.Diagnostics.SystemMetrics/Platform) reads system data
  from PerformanceStatistics and converts it to the library's units.
- [Events](src/SkyCD.Diagnostics.SystemMetrics/Events) defines a dedicated
  `EventArgs` type for each live metric.
- [Thresholds](src/SkyCD.Diagnostics.SystemMetrics/Thresholds) validates
  limits and tracks crossings independently for each value.
- [Tests](tests/SkyCD.Diagnostics.SystemMetrics.Tests) exercise the public API
  against the operating system.
