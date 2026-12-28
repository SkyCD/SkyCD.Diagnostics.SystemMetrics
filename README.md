# SkyCD.Diagnostics.SystemMetrics

A .NET 10 library for Windows, Linux, and macOS. It reports system-wide CPU and
physical memory use, and live disk read and write rates. It also reads disk
capacity and machine information on request.

```csharp
using SkyCD.Diagnostics.SystemMetrics;

await using var metrics = new SystemMetricsSource(TimeSpan.FromSeconds(1));
metrics.CpuLoadChanged += (_, load) => Console.WriteLine(load.Reading.Fraction);
metrics.MemoryUsageChanged += (_, memory) => Console.WriteLine(memory.Reading.UsedBytes);
metrics.DiskActivityChanged += (_, activity) => Console.WriteLine(activity.Reading.ReadBytesPerSecond);
var os = SystemInformationReader.ReadOperatingSystem();
var space = SystemInformationReader.ReadDiskSpace();
```

Sampling starts after the configured interval. The cached readings never trigger measurement. They are null before the first sample. Individual
metrics may also be null when the operating system cannot provide them.
CPU load is a fraction from 0 to 1 and memory is in bytes. Each event fires
only when its own reading changes. Memory events carry complete readings.
When memory is unavailable, the cached memory reading is null. Disk throughput is measured in bytes per second across disks.
An idle disk can report zero, and unavailable counters report null.
`ReadDiskSpace()` returns capacity, used space, and free space when all are
available, or null otherwise.
Read `LatestCpuLoad`, `LatestMemoryUsage`, or `LatestDiskActivity` to initialize
a listener with its latest value. The cached properties return the concrete
`CpuLoad`, `MemoryUsage`, and `DiskActivity` models. Each event exposes its
model through the event args' `Reading` property. The individual methods on
`SystemInformationReader` read machine facts on demand.

Handlers run on background threads. Dispatch UI updates to your UI thread,
keep handlers short, and unsubscribe when a listener closes. Dispose the
source asynchronously from outside its sampling callbacks to stop sampling.

The project packs independently with `dotnet pack src/SkyCD.Diagnostics.SystemMetrics -c Release`.

## Code layout

- [Sampling](src/SkyCD.Diagnostics.SystemMetrics/Sampling) runs the sampling
  loop, caches the latest reading, and delivers events.
- [Platform](src/SkyCD.Diagnostics.SystemMetrics/Platform) reads system data
  from PerformanceStatistics and converts it to the library's units.
- [Events](src/SkyCD.Diagnostics.SystemMetrics/Events) defines a dedicated
  `EventArgs` type for each live metric.
- [Models](src/SkyCD.Diagnostics.SystemMetrics/Models) defines the metric values consumers receive.
- [Tests](tests/SkyCD.Diagnostics.SystemMetrics.Tests) exercise the public API
  against the operating system.
