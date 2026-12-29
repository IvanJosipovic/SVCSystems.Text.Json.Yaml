using System.Buffers;
using System.Text;
using BenchmarkDotNet.Attributes;
using SVCSystems.Text.Json.Yaml;

namespace YamlBenchmarks;

/// <summary>
/// Benchmarks the <see cref="IBufferWriter{T}"/> serialize sinks and UTF-8 byte deserialization APIs,
/// compared against the string overloads, for the small document and the 64 KB large-scalar
/// sentinel.
/// </summary>
[MemoryDiagnoser]
public class BufferSinkBenchmarks
{
    private readonly SmallConfig _smallModel = Fixtures.CreateSmallConfig();
    private readonly LargeScalarDocument _largeModel = Fixtures.CreateLargeScalar(64);
    private byte[] _smallYaml = [];
    private byte[] _largeYaml = [];
    private string _smallYamlText = "";
    private string _largeYamlText = "";
    private readonly ArrayBufferWriter<byte> _smallWarmedWriter = new(512);
    private readonly ArrayBufferWriter<byte> _largeWarmedWriter = new(128 * 1024);

    [GlobalSetup]
    public void Setup()
    {
        _smallYaml = Encoding.UTF8.GetBytes(YamlSerializer.Serialize(_smallModel, BenchmarkJsonContext.Default.SmallConfig));
        _largeYaml = Encoding.UTF8.GetBytes(YamlSerializer.Serialize(_largeModel, BenchmarkJsonContext.Default.LargeScalarDocument));
        _smallYamlText = Encoding.UTF8.GetString(_smallYaml);
        _largeYamlText = Encoding.UTF8.GetString(_largeYaml);
    }

    // --- Serialize to IBufferWriter<byte> ---

    [Benchmark]
    public void Serialize_Small_Sink()
    {
        var buffer = new ArrayBufferWriter<byte>();
        YamlSerializer.Serialize(buffer, _smallModel, BenchmarkJsonContext.Default.SmallConfig);
    }

    [Benchmark]
    public void Serialize_Large_Sink()
    {
        var buffer = new ArrayBufferWriter<byte>();
        YamlSerializer.Serialize(buffer, _largeModel, BenchmarkJsonContext.Default.LargeScalarDocument);
    }

    [Benchmark]
    public void Serialize_Small_Sink_Prewarmed()
    {
        _smallWarmedWriter.Clear();
        YamlSerializer.Serialize(_smallWarmedWriter, _smallModel, BenchmarkJsonContext.Default.SmallConfig);
    }

    [Benchmark]
    public void Serialize_Large_Sink_Prewarmed()
    {
        _largeWarmedWriter.Clear();
        YamlSerializer.Serialize(_largeWarmedWriter, _largeModel, BenchmarkJsonContext.Default.LargeScalarDocument);
    }

    // --- Serialize to string (baseline) ---

    [Benchmark]
    public string Serialize_Small_String() =>
        YamlSerializer.Serialize(_smallModel, BenchmarkJsonContext.Default.SmallConfig);

    [Benchmark]
    public string Serialize_Large_String() =>
        YamlSerializer.Serialize(_largeModel, BenchmarkJsonContext.Default.LargeScalarDocument);

    // --- Deserialize from UTF-8 bytes ---

    [Benchmark]
    public SmallConfig? Deserialize_Small_Bytes() =>
        YamlSerializer.Deserialize(_smallYaml, BenchmarkJsonContext.Default.SmallConfig);

    [Benchmark]
    public LargeScalarDocument? Deserialize_Large_Bytes() =>
        YamlSerializer.Deserialize(_largeYaml, BenchmarkJsonContext.Default.LargeScalarDocument);

    // --- Deserialize from string (baseline) ---

    [Benchmark]
    public SmallConfig? Deserialize_Small_String() =>
        YamlSerializer.Deserialize(_smallYamlText, BenchmarkJsonContext.Default.SmallConfig);

    [Benchmark]
    public LargeScalarDocument? Deserialize_Large_String() =>
        YamlSerializer.Deserialize(_largeYamlText, BenchmarkJsonContext.Default.LargeScalarDocument);
}
