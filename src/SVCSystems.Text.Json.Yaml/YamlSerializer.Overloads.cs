using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SVCSystems.Text.Json.Yaml;

public static partial class YamlSerializer
{
    private const string ReflectionWarning = "JSON serialization may require reflection or dynamic code. Use a JsonTypeInfo<T> overload for trimming and Native AOT support.";

    /// <summary>Serializes a value using default JSON and YAML options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static string Serialize<T>(T value) => Serialize(value, (JsonSerializerOptions?)null, null);

    /// <summary>Serializes a value using JSON options and default YAML options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static string Serialize<T>(T value, JsonSerializerOptions? jsonOptions) => Serialize(value, jsonOptions, null);

    /// <summary>Serializes a value using a JSON contract and default YAML options.</summary>
    public static string Serialize<T>(T value, JsonTypeInfo<T> jsonTypeInfo) => Serialize(value, jsonTypeInfo, null);

    /// <summary>Serializes a value to UTF-8 bytes using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static byte[] SerializeToUtf8Bytes<T>(T value) => SerializeToUtf8Bytes(value, (JsonSerializerOptions?)null, null);

    /// <summary>Serializes a value to UTF-8 bytes using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static byte[] SerializeToUtf8Bytes<T>(T value, JsonSerializerOptions? jsonOptions) => SerializeToUtf8Bytes(value, jsonOptions, null);

    /// <summary>Serializes a value to UTF-8 bytes using a JSON contract.</summary>
    public static byte[] SerializeToUtf8Bytes<T>(T value, JsonTypeInfo<T> jsonTypeInfo) => SerializeToUtf8Bytes(value, jsonTypeInfo, null);

    /// <summary>Serializes a value to a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static void Serialize<T>(Stream stream, T value) => Serialize(stream, value, (JsonSerializerOptions?)null, null);

    /// <summary>Serializes a value to a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static void Serialize<T>(Stream stream, T value, JsonSerializerOptions? jsonOptions) => Serialize(stream, value, jsonOptions, null);

    /// <summary>Serializes a value to a stream using a JSON contract.</summary>
    public static void Serialize<T>(Stream stream, T value, JsonTypeInfo<T> jsonTypeInfo) => Serialize(stream, value, jsonTypeInfo, null);

    /// <summary>Serializes a value to a buffer using a JSON contract.</summary>
    public static void Serialize<T>(IBufferWriter<byte> writer, T value, JsonTypeInfo<T> jsonTypeInfo) => Serialize(writer, value, jsonTypeInfo, null);

    /// <summary>Serializes values as separate documents using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static string SerializeDocuments<T>(IEnumerable<T> values) => SerializeDocuments(values, (JsonSerializerOptions?)null, null);

    /// <summary>Serializes values as separate documents using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static string SerializeDocuments<T>(IEnumerable<T> values, JsonSerializerOptions? jsonOptions) => SerializeDocuments(values, jsonOptions, null);

    /// <summary>Serializes values as separate documents using a JSON contract.</summary>
    public static string SerializeDocuments<T>(IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo) => SerializeDocuments(values, jsonTypeInfo, null);

    /// <summary>Serializes multiple values to a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static void SerializeDocuments<T>(Stream stream, IEnumerable<T> values) => SerializeDocuments(stream, values, (JsonSerializerOptions?)null, null);

    /// <summary>Serializes multiple values to a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static void SerializeDocuments<T>(Stream stream, IEnumerable<T> values, JsonSerializerOptions? jsonOptions) => SerializeDocuments(stream, values, jsonOptions, null);

    /// <summary>Serializes multiple values to a stream using a JSON contract.</summary>
    public static void SerializeDocuments<T>(Stream stream, IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo) => SerializeDocuments(stream, values, jsonTypeInfo, null);

    /// <summary>Serializes multiple values to a buffer using a JSON contract.</summary>
    public static void SerializeDocuments<T>(IBufferWriter<byte> writer, IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo) => SerializeDocuments(writer, values, jsonTypeInfo, null);

    /// <summary>Asynchronously serializes multiple values to a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values) => SerializeDocumentsAsync(stream, values, (JsonSerializerOptions?)null, null, default);

    /// <summary>Asynchronously serializes multiple values to a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values, JsonSerializerOptions? jsonOptions) => SerializeDocumentsAsync(stream, values, jsonOptions, null, default);

    /// <summary>Asynchronously serializes multiple values to a stream using JSON options and cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values, JsonSerializerOptions? jsonOptions, CancellationToken cancellationToken) => SerializeDocumentsAsync(stream, values, jsonOptions, null, cancellationToken);

    /// <summary>Asynchronously serializes multiple values to a stream with cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values, CancellationToken cancellationToken) => SerializeDocumentsAsync(stream, values, (JsonSerializerOptions?)null, null, cancellationToken);

    /// <summary>Asynchronously serializes multiple values to a stream using a JSON contract.</summary>
    public static Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo) => SerializeDocumentsAsync(stream, values, jsonTypeInfo, null, default);

    /// <summary>Asynchronously serializes multiple values to a stream using a JSON contract and cancellation.</summary>
    public static Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken) => SerializeDocumentsAsync(stream, values, jsonTypeInfo, null, cancellationToken);

    /// <summary>Deserializes a YAML string using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(string yaml) => Deserialize<T>(yaml, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes a YAML string using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(string yaml, JsonSerializerOptions? jsonOptions) => Deserialize<T>(yaml, jsonOptions, null);

    /// <summary>Deserializes a YAML string using a JSON contract.</summary>
    public static T? Deserialize<T>(string yaml, JsonTypeInfo<T> jsonTypeInfo) => Deserialize(yaml, jsonTypeInfo, null);

    /// <summary>Deserializes the first YAML document using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? DeserializeFirstDocument<T>(string yaml) => DeserializeFirstDocument<T>(yaml, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes the first YAML document using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? DeserializeFirstDocument<T>(string yaml, JsonSerializerOptions? jsonOptions) => DeserializeFirstDocument<T>(yaml, jsonOptions, null);

    /// <summary>Deserializes the first YAML document using a JSON contract.</summary>
    public static T? DeserializeFirstDocument<T>(string yaml, JsonTypeInfo<T> jsonTypeInfo) => DeserializeFirstDocument(yaml, jsonTypeInfo, null);

    /// <summary>Deserializes the first YAML document from a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? DeserializeFirstDocument<T>(Stream stream) => DeserializeFirstDocument<T>(stream, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes the first YAML document from a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? DeserializeFirstDocument<T>(Stream stream, JsonSerializerOptions? jsonOptions) => DeserializeFirstDocument<T>(stream, jsonOptions, null);

    /// <summary>Deserializes the first YAML document from a stream using a JSON contract.</summary>
    public static T? DeserializeFirstDocument<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo) => DeserializeFirstDocument(stream, jsonTypeInfo, null);

    /// <summary>Deserializes all YAML documents from a string using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static List<T?> DeserializeDocuments<T>(string yaml) => DeserializeDocuments<T>(yaml, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes all YAML documents from a string using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static List<T?> DeserializeDocuments<T>(string yaml, JsonSerializerOptions? jsonOptions) => DeserializeDocuments<T>(yaml, jsonOptions, null);

    /// <summary>Deserializes all YAML documents from a string using a JSON contract.</summary>
    public static List<T?> DeserializeDocuments<T>(string yaml, JsonTypeInfo<T> jsonTypeInfo) => DeserializeDocuments(yaml, jsonTypeInfo, null);

    /// <summary>Deserializes all YAML documents from a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static List<T?> DeserializeDocuments<T>(Stream stream) => DeserializeDocuments<T>(stream, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes all YAML documents from a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static List<T?> DeserializeDocuments<T>(Stream stream, JsonSerializerOptions? jsonOptions) => DeserializeDocuments<T>(stream, jsonOptions, null);

    /// <summary>Deserializes all YAML documents from a stream using a JSON contract.</summary>
    public static List<T?> DeserializeDocuments<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo) => DeserializeDocuments(stream, jsonTypeInfo, null);

    /// <summary>Deserializes all YAML documents from UTF-8 bytes using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static List<T?> DeserializeDocuments<T>(ReadOnlyMemory<byte> utf8Yaml) => DeserializeDocuments<T>(utf8Yaml, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes all YAML documents from UTF-8 bytes using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static List<T?> DeserializeDocuments<T>(ReadOnlyMemory<byte> utf8Yaml, JsonSerializerOptions? jsonOptions) => DeserializeDocuments<T>(utf8Yaml, jsonOptions, null);

    /// <summary>Deserializes all YAML documents from UTF-8 bytes using a JSON contract.</summary>
    public static List<T?> DeserializeDocuments<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo) => DeserializeDocuments(utf8Yaml, jsonTypeInfo, null);

    /// <summary>Deserializes all YAML documents from a UTF-8 sequence using a JSON contract.</summary>
    public static List<T?> DeserializeDocuments<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo) => DeserializeDocuments(utf8Yaml, jsonTypeInfo, null);

    /// <summary>Asynchronously deserializes all YAML documents from a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream) => DeserializeDocumentsAsync<T>(stream, (JsonSerializerOptions?)null, null, default);

    /// <summary>Asynchronously deserializes all YAML documents from a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions) => DeserializeDocumentsAsync<T>(stream, jsonOptions, null, default);

    /// <summary>Asynchronously deserializes all YAML documents from a stream using JSON and YAML options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions) => DeserializeDocumentsAsync<T>(stream, jsonOptions, yamlOptions, default);

    /// <summary>Asynchronously deserializes all YAML documents from a stream using JSON options and cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions, CancellationToken cancellationToken) => DeserializeDocumentsAsync<T>(stream, jsonOptions, null, cancellationToken);

    /// <summary>Asynchronously deserializes all YAML documents from a stream with cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, CancellationToken cancellationToken) => DeserializeDocumentsAsync<T>(stream, (JsonSerializerOptions?)null, null, cancellationToken);

    /// <summary>Asynchronously deserializes all YAML documents from a stream using a JSON contract.</summary>
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo) => DeserializeDocumentsAsync(stream, jsonTypeInfo, null, default);

    /// <summary>Asynchronously deserializes all YAML documents from a stream using a JSON contract and YAML options.</summary>
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions) => DeserializeDocumentsAsync(stream, jsonTypeInfo, yamlOptions, default);

    /// <summary>Asynchronously deserializes all YAML documents from a stream using a JSON contract and cancellation.</summary>
    public static Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken) => DeserializeDocumentsAsync(stream, jsonTypeInfo, null, cancellationToken);

    /// <summary>Deserializes a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(Stream stream) => Deserialize<T>(stream, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(Stream stream, JsonSerializerOptions? jsonOptions) => Deserialize<T>(stream, jsonOptions, null);

    /// <summary>Deserializes a stream using a JSON contract.</summary>
    public static T? Deserialize<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo) => Deserialize(stream, jsonTypeInfo, null);

    /// <summary>Deserializes UTF-8 YAML using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(ReadOnlyMemory<byte> utf8Yaml) => Deserialize<T>(utf8Yaml, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes UTF-8 YAML using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(ReadOnlyMemory<byte> utf8Yaml, JsonSerializerOptions? jsonOptions) => Deserialize<T>(utf8Yaml, jsonOptions, null);

    /// <summary>Deserializes UTF-8 YAML using a JSON contract.</summary>
    public static T? Deserialize<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo) => Deserialize(utf8Yaml, jsonTypeInfo, null);

    /// <summary>Deserializes a UTF-8 span using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(ReadOnlySpan<byte> utf8Yaml) => Deserialize<T>(utf8Yaml, (JsonSerializerOptions?)null, null);

    /// <summary>Deserializes a UTF-8 span using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static T? Deserialize<T>(ReadOnlySpan<byte> utf8Yaml, JsonSerializerOptions? jsonOptions) => Deserialize<T>(utf8Yaml, jsonOptions, null);

    /// <summary>Deserializes a UTF-8 sequence using a JSON contract.</summary>
    public static T? Deserialize<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo) => Deserialize(utf8Yaml, jsonTypeInfo, null);

    /// <summary>Asynchronously serializes a value to a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeAsync<T>(Stream stream, T value) => SerializeAsync(stream, value, (JsonSerializerOptions?)null, null, default);

    /// <summary>Asynchronously serializes a value to a stream with cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken) => SerializeAsync(stream, value, (JsonSerializerOptions?)null, null, cancellationToken);

    /// <summary>Asynchronously serializes a value to a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeAsync<T>(Stream stream, T value, JsonSerializerOptions? jsonOptions) => SerializeAsync(stream, value, jsonOptions, null, default);

    /// <summary>Asynchronously serializes a value to a stream using JSON options and cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeAsync<T>(Stream stream, T value, JsonSerializerOptions? jsonOptions, CancellationToken cancellationToken) => SerializeAsync(stream, value, jsonOptions, null, cancellationToken);

    /// <summary>Asynchronously serializes a value to a stream using JSON and YAML options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task SerializeAsync<T>(Stream stream, T value, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions) => SerializeAsync(stream, value, jsonOptions, yamlOptions, default);

    /// <summary>Asynchronously serializes a value to a stream using a JSON contract.</summary>
    public static Task SerializeAsync<T>(Stream stream, T value, JsonTypeInfo<T> jsonTypeInfo) => SerializeAsync(stream, value, jsonTypeInfo, null, default);

    /// <summary>Asynchronously serializes a value to a stream using a JSON contract and cancellation token.</summary>
    public static Task SerializeAsync<T>(Stream stream, T value, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken) => SerializeAsync(stream, value, jsonTypeInfo, null, cancellationToken);

    /// <summary>Asynchronously serializes a value to a stream using a JSON contract and YAML options.</summary>
    public static Task SerializeAsync<T>(Stream stream, T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions) => SerializeAsync(stream, value, jsonTypeInfo, yamlOptions, default);

    /// <summary>Serializes a value to a buffer using a JSON contract.</summary>
    public static Task SerializeAsync<T>(IBufferWriter<byte> writer, T value, JsonTypeInfo<T> jsonTypeInfo) => SerializeAsync(writer, value, jsonTypeInfo, null, default);

    /// <summary>Serializes a value to a buffer using a JSON contract and cancellation token.</summary>
    public static Task SerializeAsync<T>(IBufferWriter<byte> writer, T value, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken) => SerializeAsync(writer, value, jsonTypeInfo, null, cancellationToken);

    /// <summary>Serializes a value to a buffer using a JSON contract and YAML options.</summary>
    public static Task SerializeAsync<T>(IBufferWriter<byte> writer, T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions) => SerializeAsync(writer, value, jsonTypeInfo, yamlOptions, default);

    /// <summary>Asynchronously deserializes a stream using default options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<T?> DeserializeAsync<T>(Stream stream) => DeserializeAsync<T>(stream, (JsonSerializerOptions?)null, null, default);

    /// <summary>Asynchronously deserializes a stream with cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<T?> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken) => DeserializeAsync<T>(stream, (JsonSerializerOptions?)null, null, cancellationToken);

    /// <summary>Asynchronously deserializes a stream using JSON options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<T?> DeserializeAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions) => DeserializeAsync<T>(stream, jsonOptions, null, default);

    /// <summary>Asynchronously deserializes a stream using JSON options and cancellation.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<T?> DeserializeAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions, CancellationToken cancellationToken) => DeserializeAsync<T>(stream, jsonOptions, null, cancellationToken);

    /// <summary>Asynchronously deserializes a stream using JSON and YAML options.</summary>
    [RequiresUnreferencedCode(ReflectionWarning), RequiresDynamicCode(ReflectionWarning)]
    public static Task<T?> DeserializeAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions) => DeserializeAsync<T>(stream, jsonOptions, yamlOptions, default);

    /// <summary>Asynchronously deserializes a stream using a JSON contract.</summary>
    public static Task<T?> DeserializeAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo) => DeserializeAsync(stream, jsonTypeInfo, null, default);

    /// <summary>Asynchronously deserializes a stream using a JSON contract and cancellation token.</summary>
    public static Task<T?> DeserializeAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken) => DeserializeAsync(stream, jsonTypeInfo, null, cancellationToken);

    /// <summary>Asynchronously deserializes a stream using a JSON contract and YAML options.</summary>
    public static Task<T?> DeserializeAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions) => DeserializeAsync(stream, jsonTypeInfo, yamlOptions, default);

    /// <summary>Deserializes UTF-8 YAML using a JSON contract.</summary>
    public static Task<T?> DeserializeAsync<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo) => DeserializeAsync(utf8Yaml, jsonTypeInfo, null, default);

    /// <summary>Deserializes UTF-8 YAML using a JSON contract and cancellation token.</summary>
    public static Task<T?> DeserializeAsync<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken) => DeserializeAsync(utf8Yaml, jsonTypeInfo, null, cancellationToken);

    /// <summary>Deserializes UTF-8 YAML using a JSON contract and YAML options.</summary>
    public static Task<T?> DeserializeAsync<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions) => DeserializeAsync(utf8Yaml, jsonTypeInfo, yamlOptions, default);

    /// <summary>Deserializes a UTF-8 sequence using a JSON contract.</summary>
    public static Task<T?> DeserializeAsync<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo) => DeserializeAsync(utf8Yaml, jsonTypeInfo, null, default);

    /// <summary>Deserializes a UTF-8 sequence using a JSON contract and cancellation token.</summary>
    public static Task<T?> DeserializeAsync<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken) => DeserializeAsync(utf8Yaml, jsonTypeInfo, null, cancellationToken);

    /// <summary>Deserializes a UTF-8 sequence using a JSON contract and YAML options.</summary>
    public static Task<T?> DeserializeAsync<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions) => DeserializeAsync(utf8Yaml, jsonTypeInfo, yamlOptions, default);
}
