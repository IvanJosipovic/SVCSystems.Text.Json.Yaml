# Benchmarks

Benchmarks use BenchmarkDotNet and compare this library's reflection and source-generated modes
with YamlDotNet's reflection-based serializer.

## Run

```sh
dotnet run --project benchmarks/SVCSystems.Text.Json.Yaml.Benchmarks -c Release -- --filter '*'
```

Results vary by runtime, operating system, CPU, and BenchmarkDotNet version. Treat recorded values
as historical observations rather than performance guarantees.

## Historical results

BenchmarkDotNet `ShortRun`, Linux x64, .NET 11. Time and allocation ratios use the matching
YamlDotNet reflection operation as the `1.00x` baseline.

| Scenario | Serialize time | Serialize allocation | Deserialize time | Deserialize allocation |
|---|---:|---:|---:|---:|
| Small config (6 properties) | 0.30x | 0.27x | 0.78x | 0.88x |
| Kubernetes manifest (10 containers) | 0.41x | 0.45x | 0.74x | 1.06x |
| 1,000 item list | 0.32x | 0.46x | 0.64x | 1.06x |
| 64 KB scalar document | 0.93x | 0.92x | 0.65x | 1.44x |

Reflection mode tracked source-generated mode closely (within about 5–10%). Structured-data
serialization was faster and allocated less than YamlDotNet's reflection-based object engine in
these runs.

## Sync versus async streams

Measured with `MemoryStream` and no device I/O:

| Operation | Sync | Async | Observation |
|---|---:|---:|---|
| Serialize small | 17.4 µs / 4.98 KB | 18.0 µs / 4.98 KB | Approximately equal |
| Serialize 64 KB scalar | 3,311 µs / 194.25 KB | 3,515 µs / 194.30 KB | Allocation parity |
| Deserialize small | 38.4 µs / 19.64 KB | 44.5 µs / 18.63 KB | Async slightly slower and lighter |
| Deserialize 64 KB scalar | 2,274 µs / 410.76 KB | 2,482 µs / 409.78 KB | Allocation parity |

Serialization buffers the complete document before writing. Deserialization decodes UTF-8
incrementally, but the YAML scanner requires the input to be replayable, so async stream input is
staged in pooled buffers.

Prefer synchronous APIs for memory-constrained large payloads. Prefer asynchronous APIs when stream
I/O or cancellation matters.

## Recent targeted runs

Additional `ShortRun` observations on Windows x64, .NET 11 included the direct stream/buffer and
Kubernetes hot paths. These figures came from one local run and should be used only to identify
regressions or guide repeatable comparison, not as stable performance claims:

| Scenario | Time | Allocated |
|---|---:|---:|
| Prewarmed 64 KB `IBufferWriter<byte>` sink | about 984 µs | about 130 KB |
| Kubernetes merge with duplicate rejection | about 33 µs | about 36 KB |
| Kubernetes merge with `LastWins` | about 35 µs | about 37 KB |
| 100-document serialization to string | comparable CPU to stream | about 561 KB |
| 100-document serialization to stream | comparable CPU to string | about 495 KB |

The direct stream benchmark avoids the transient per-document byte iteration used by the older
string-aggregation path. CPU parity means neither API was consistently faster in this ShortRun;
the reproducible signal was lower allocation for streaming. Cold and prewarmed sinks should always
be compared separately because growing the destination buffer dominates a cold-run allocation
result. Re-run on each target runtime/OS before making release-performance decisions.

## Known performance limitation

A single very large scalar incurs extra deserialization allocations inside YamlDotNet's scanner
because it materializes the scalar as UTF-16 text while scanning. The current pipeline cannot
eliminate that scanner-internal allocation.
