[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Diagnostics.SystemMetrics?style=flat-square&label=license&color=blue&logo=opensourceinitiative&logoColor=white)](https://github.com/SkyCD/SkyCD.Diagnostics.SystemMetrics/blob/main/LICENSE)
[![Release](https://img.shields.io/github/v/tag/SkyCD/SkyCD.Diagnostics.SystemMetrics?style=flat-square&sort=semver&logo=github&logoColor=white&label=release&color=brightgreen)](https://github.com/SkyCD/SkyCD.Diagnostics.SystemMetrics/tags)
[![Build](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Diagnostics.SystemMetrics/ci.yml?style=flat-square&branch=main&logo=github&logoColor=white&label=build)](https://github.com/SkyCD/SkyCD.Diagnostics.SystemMetrics/actions/workflows/ci.yml?branch=main)
[![NuGet downloads](https://img.shields.io/nuget/dt/SkyCD.Diagnostics.SystemMetrics?style=flat-square&logo=nuget&logoColor=white)](https://www.nuget.org/packages/SkyCD.Diagnostics.SystemMetrics)
[![.NET](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FSkyCD%2FSkyCD.Diagnostics.SystemMetrics%2Fmain%2Fsrc%2FSkyCD.Diagnostics.SystemMetrics%2FSkyCD.Diagnostics.SystemMetrics.csproj&query=%2F%2FTargetFramework%5B1%5D&label=.NET&color=512BD4&logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/core/versions/)

# SkyCD.Diagnostics.SystemMetrics

SkyCD.Diagnostics.SystemMetrics monitors system-wide CPU load, memory usage,
disk throughput, and disk space on Windows, Linux, and macOS. It targets
.NET 10 and also exposes operating system and processor information.

## Why this library?

- A diagnostics panel can subscribe to each metric and update only when its
  reading changes. A background task can subscribe to a threshold to react
  when load rises or falls.
- Apps use the same event types on all supported platforms. The library uses
  PerformanceStatistics internally and works independently of the SkyCD app,
  plugin SDK, and UI framework.

## Installation

### From NuGet.org

The release workflow publishes to NuGet.org through Trusted Publishing.
After the first release, install the package from your project directory.

```sh
dotnet add package SkyCD.Diagnostics.SystemMetrics
```

### From source

Use the .NET 10 SDK to restore and build a local package.

```sh
git clone https://github.com/SkyCD/SkyCD.Diagnostics.SystemMetrics.git
cd SkyCD.Diagnostics.SystemMetrics
dotnet restore SkyCD.Diagnostics.SystemMetrics.slnx --locked-mode
dotnet pack src/SkyCD.Diagnostics.SystemMetrics -c Release --no-restore -o artifacts
dotnet nuget add source "$PWD/artifacts" --name skycd-system-metrics-local
```

Then run `dotnet add package SkyCD.Diagnostics.SystemMetrics` from the
consuming project directory.

## Usage

### Subscribe to live metrics

```csharp
using SkyCD.Diagnostics.SystemMetrics;

await using var metrics = new SystemMetricsSource(TimeSpan.FromSeconds(1));
metrics.CpuLoadChanged += (_, load) => Console.WriteLine(load.Fraction);
metrics.MemoryUsageChanged += (_, memory) => Console.WriteLine(memory.UsedBytes);
metrics.DiskActivityChanged += (_, activity) => Console.WriteLine(activity.ReadBytesPerSecond);
metrics.DiskSpaceChanged += (_, space) => Console.WriteLine(space.FreeBytes);

await Task.Delay(TimeSpan.FromSeconds(5));
```

Sampling begins after the first interval. Each event fires when its reading
changes. CPU load is a fraction from 0 to 1, memory and disk space are in
bytes, and disk throughput is in bytes per second across disks. CPU and disk
throughput can contain null values when unavailable. Memory and disk space
events carry complete readings.

Handlers run on the sampling worker. Dispatch UI updates to the UI thread,
keep handlers short, and detach them when the listener closes. Dispose the
source asynchronously from outside its callbacks. A handler exception stops
sampling and propagates when the source is disposed.

### Watch a threshold

```csharp
const double limit = 0.8;
metrics.CpuLoadThresholds[limit].Crossed += (_, load) =>
    Console.WriteLine(load.Fraction >= limit ? "CPU reached the limit" : "CPU fell below the limit");
```

The collection key is the trigger value. The same key returns the same
threshold, which supports multiple handlers and is the event sender.
Threshold handlers receive the usual metric event args. Use `-=` to detach a
handler or `Remove(value)` to stop monitoring that value entirely. Collections
expose `Count` and support `foreach`.

CPU, memory, and disk space thresholds use fractions from 0 to 1. Disk read
and write thresholds use bytes per second. The first available reading at
or above the limit fires the event. Later readings fire it when they cross
the limit in either direction. Missing readings leave the threshold state
unchanged.

### Read machine information

```csharp
var os = SystemInformationReader.OperatingSystem;
var architecture = SystemInformationReader.OperatingSystemArchitecture;
var processorCount = SystemInformationReader.LogicalProcessorCount;
var processorModel = SystemInformationReader.ProcessorModel;
```

These read-only properties are available independently of live sampling.

## Testing & Quality

```sh
dotnet restore SkyCD.Diagnostics.SystemMetrics.slnx --locked-mode
dotnet format SkyCD.Diagnostics.SystemMetrics.slnx --verify-no-changes --no-restore --verbosity minimal
dotnet test SkyCD.Diagnostics.SystemMetrics.slnx -c Release --no-restore
dotnet pack src/SkyCD.Diagnostics.SystemMetrics -c Release --no-build -o artifacts
```

CI runs on Linux, Windows, and macOS. The Linux job also checks dependency
licenses with Trivy. Release tags are checked against the package version
and the main branch before publishing. See the [CI workflow](.github/workflows/ci.yml).

The source is grouped into [Sampling](src/SkyCD.Diagnostics.SystemMetrics/Sampling),
[Platform](src/SkyCD.Diagnostics.SystemMetrics/Platform),
[Events](src/SkyCD.Diagnostics.SystemMetrics/Events), and
[Thresholds](src/SkyCD.Diagnostics.SystemMetrics/Thresholds).
Tests live in [SkyCD.Diagnostics.SystemMetrics.Tests](tests/SkyCD.Diagnostics.SystemMetrics.Tests).

## Contributing

- Include the package version, operating system, and a minimal reproduction
  in [library bug reports](https://github.com/SkyCD/SkyCD.Diagnostics.SystemMetrics/issues).
  Report app behavior in [SkyCD](https://github.com/SkyCD/SkyCD/issues).
- Use one branch per issue and start commit messages with the issue number
  in brackets, such as `[3389]`.
- Target `main` with pull requests, link the issue, and list the checks you ran
  from [Testing & Quality](#testing--quality).

The source and package are licensed under [BSD-2-Clause](LICENSE). The NuGet
package includes the license and this README.

## Third-party licenses

| Component | Role | License |
| --- | --- | --- |
| [PerformanceStatistics](https://github.com/jchristn/PerformanceStatistics) | Cross-platform system counters and processor information | MIT |
| [System.Diagnostics.PerformanceCounter](https://github.com/dotnet/runtime) | Windows performance counters used by PerformanceStatistics | MIT |
| [System.Configuration.ConfigurationManager, System.Diagnostics.EventLog, and System.Security.Cryptography.ProtectedData](https://github.com/dotnet/runtime) | Transitive runtime dependencies | MIT |

Resolved dependency versions are listed in the [package lock file](src/SkyCD.Diagnostics.SystemMetrics/packages.lock.json).
