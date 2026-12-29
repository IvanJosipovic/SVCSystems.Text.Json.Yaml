using BenchmarkDotNet.Attributes;
using SVCSystems.Text.Json.Yaml;

namespace YamlBenchmarks;

[MemoryDiagnoser]
public class MultiDocumentBenchmarks
{
    private readonly SmallConfig[] _documents = Enumerable.Range(0, 100)
        .Select(_ => Fixtures.CreateSmallConfig())
        .ToArray();

    [Benchmark]
    public string SerializeDocuments_String() =>
        YamlSerializer.SerializeDocuments(_documents, BenchmarkJsonContext.Default.SmallConfig);

    [Benchmark]
    public long SerializeDocuments_Stream()
    {
        using var stream = new MemoryStream();
        YamlSerializer.SerializeDocuments(stream, _documents, BenchmarkJsonContext.Default.SmallConfig);
        return stream.Length;
    }
}
