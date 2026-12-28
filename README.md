# SkyCD.Diagnostics.SystemMetrics

A .NET 10 library for Windows, Linux, and macOS. It reports system-wide CPU and
physical memory use and collects OS and processor information on request.

```csharp
using SkyCD.Diagnostics.SystemMetrics;

await using var metrics = new SystemMetricsSource(TimeSpan.FromSeconds(1));
metrics.CpuLoadChanged += (_, load) => Console.WriteLine(load);
metrics.MemoryUsageChanged += (_, memory) => Console.WriteLine(memory);
var system = await SystemInformationReader.ReadAsync();
```

Sampling starts after the configured interval. Polling `LatestSample` never
triggers measurement. It returns null before the first sample. Individual
metrics may also be null when the operating system cannot provide them.
CPU load is a fraction from 0 to 1 and memory is in bytes. Each event fires
only when its own reading changes, including when a reading becomes available
or unavailable. Read `LatestSample` to initialize a new listener with the
current values. Machine information is read on demand through
`SystemInformationReader.Read()` or `ReadAsync()`.

Handlers run on background threads. Dispatch UI updates to your UI thread,
keep handlers short, and unsubscribe when a listener closes. Dispose the
source asynchronously from outside its sampling callbacks to stop sampling.

The project packs independently with `dotnet pack src/SkyCD.Diagnostics.SystemMetrics -c Release`.

## Code layout

- [Sampling](src/SkyCD.Diagnostics.SystemMetrics/Sampling) runs the sampling
  loop, caches the latest reading, and delivers events.
- [Platform](src/SkyCD.Diagnostics.SystemMetrics/Platform) reads system data
  from PerformanceStatistics and converts it to the library's units.
- [Models](src/SkyCD.Diagnostics.SystemMetrics/Models) defines the samples and
  system information snapshots consumers receive.
- [Tests](tests/SkyCD.Diagnostics.SystemMetrics.Tests) exercise the public API
  against the operating system.
