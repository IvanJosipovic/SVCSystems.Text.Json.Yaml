using System.Buffers;
using BenchmarkDotNet.Attributes;
using SVCSystems.Text.Json.Yaml;

namespace YamlBenchmarks;

[MemoryDiagnoser]
public class CompatibilityAndHotPathBenchmarks
{
    private readonly LargeScalarDocument _large = Fixtures.CreateLargeScalar(64);
    private readonly ArrayBufferWriter<byte> _writer = new(128 * 1024);
    private readonly YamlSerializerOptions _kubernetes = new() { Compatibility = YamlCompatibility.Kubernetes };
    private readonly YamlSerializerOptions _lastWins = new()
    {
        Compatibility = YamlCompatibility.Kubernetes,
        DuplicateKeyHandling = YamlDuplicateKeyHandling.LastWins,
    };
    private readonly string _mergedYaml = string.Join(Environment.NewLine,
        "base: &base {name: base, replicas: 1, image: api, 1: integerKey}",
        "override: &override {replicas: 2, image: worker, yes: booleanKey}",
        "target: {<<: [*base, *override], name: explicit, image: final}");

    [Benchmark]
    public void Serialize_Large_Sink_Prewarmed()
    {
        _writer.Clear();
        YamlSerializer.Serialize(_writer, _large, BenchmarkJsonContext.Default.LargeScalarDocument);
    }

    [Benchmark]
    public object? Deserialize_Kubernetes_Merge_Reject()
    {
        return YamlSerializer.Deserialize(
            _mergedYaml,
            BenchmarkJsonContext.Default.JsonElement,
            _kubernetes);
    }

    [Benchmark]
    public object? Deserialize_Kubernetes_Merge_LastWins()
    {
        return YamlSerializer.Deserialize(
            _mergedYaml,
            BenchmarkJsonContext.Default.JsonElement,
            _lastWins);
    }
}
