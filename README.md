# SVCSystems.Text.Json.Yaml

[![Nuget](https://img.shields.io/nuget/vpre/SVCSystems.Text.Json.Yaml.svg?style=flat-square)](https://www.nuget.org/packages/SVCSystems.Text.Json.Yaml)
[![Downloads](https://img.shields.io/nuget/dt/SVCSystems.Text.Json.Yaml.svg?style=flat-square)](https://www.nuget.org/packages/SVCSystems.Text.Json.Yaml)
[![codecov](https://codecov.io/gh/IvanJosipovic/SVCSystems.Text.Json.Yaml/graph/badge.svg?token=VjTYjTh4oA)](https://codecov.io/gh/IvanJosipovic/SVCSystems.Text.Json.Yaml)

YAML serialization and deserialization for .NET powered by the existing `System.Text.Json`
serialization infrastructure.

Reuse the contracts you already have: `JsonSerializerOptions`, `JsonSerializerContext`,
`JsonTypeInfo<T>`, converters and attributes. There is no separate YAML serialization contract to
maintain, and no second source generator.

- **`System.Text.Json` is authoritative for .NET object serialization.** Property naming, custom
  converters, polymorphism, null handling, number handling and reference handling are all owned by
  the options you already use.
- **[YamlDotNet](https://github.com/aaubry/YamlDotNet) is an implementation detail.** It parses and
  emits YAML; its object graph engine and builder APIs are not exposed.
- **JSON tokens are bridged directly to YAML events.** Objects are not materialized as
  `JsonNode`, `JsonDocument`, or dictionaries in between.
- **Works with or without source generated contexts**, and supports Native AOT when source
  generated contracts are supplied.

## Installation

```sh
dotnet add package SVCSystems.Text.Json.Yaml
```

Targets .NET 10 and .NET 11.

## Contents

- [Basic serialization](#basic-serialization)
- [JSON and YAML options](#json-and-yaml-options)
- [Choosing an overload](#choosing-an-overload)
- [YAML errors](#yaml-errors)
- [Source generated contracts](#source-generated-contracts)
- [Streams and asynchronous APIs](#streams)
- [Multiple documents](#multi-document-streams)
- [Native AOT](#native-aot)
- [YAML scalar handling](#yaml-scalar-handling)
- [Supported YAML subset](#supported-yaml-subset)
- [Known limitations](#known-limitations)

## Basic serialization

```csharp
using SVCSystems.Text.Json.Yaml;

public sealed class Person
{
    public string Name { get; set; } = "";
    public int Age { get; set; }
}

var person = new Person { Name = "John", Age = 30 };

var yaml = YamlSerializer.Serialize(person);
// Name: John
// Age: 30

var result = YamlSerializer.Deserialize<Person>(yaml);
```

## Basic deserialization

```csharp
var person = YamlSerializer.Deserialize<Person>("""
    Name: Jane
    Age: 42
    """);
```

## JSON and YAML options

There are two separate configuration objects:

- `JsonSerializerOptions` controls .NET object mapping, including property names and custom converters.
- `YamlSerializerOptions` controls YAML formatting and parsing.

### Using `JsonSerializerOptions`

JSON settings are passed directly to `System.Text.Json`:

```csharp
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
};

var yaml = YamlSerializer.Serialize(person, jsonOptions: jsonOptions);
var roundTrip = YamlSerializer.Deserialize<Person>(yaml, jsonOptions);
```

Reflection-based overloads accept `JsonSerializerOptions` and are annotated with
`RequiresUnreferencedCode` and `RequiresDynamicCode`. For trimming and Native AOT, use the
`JsonTypeInfo<T>` overloads described below.

`WriteIndented` controls JSON formatting; it does not control YAML indentation. Use
`YamlSerializerOptions.IndentSize` for YAML.

### API shapes

The serializer supports these common input and output shapes:

| Operation | Supported shapes |
|---|---|
| Serialize | `string`, `Stream`, `byte[]`; `IBufferWriter<byte>` with `JsonTypeInfo<T>` |
| Deserialize | `string`, `Stream`, `byte[]`, `ReadOnlyMemory<byte>` |
| Asynchronous | `Stream`; UTF-8 memory and buffer-writer overloads with `JsonTypeInfo<T>` |
| UTF-8 | `SerializeToUtf8Bytes<T>()` |

Both reflection-based and source-generated overloads accept `YamlSerializerOptions` as the final
YAML-specific option argument.

### Using `YamlSerializerOptions`

`YamlSerializerOptions` contains only YAML specific settings:

```csharp
public sealed class YamlSerializerOptions
{
    public int IndentSize { get; set; } = 2;          // 1..9 spaces for nested block collections
    public bool EmitDocumentStart { get; set; }        // emit an explicit '---' marker
    public bool UseFlowStyle { get; set; }             // {a: 1} and [1, 2] instead of block style
    public YamlScalarSchema ScalarSchema { get; set; } = YamlScalarSchema.Core; // or Json
    public YamlCompatibility Compatibility { get; set; } = YamlCompatibility.Yaml12;
    public YamlDuplicateKeyHandling DuplicateKeyHandling { get; set; } // Reject by default
    public int Width { get; set; } = int.MaxValue;      // YamlDotNet default; effectively disables folding width
    public int MaxSimpleKeyLength { get; set; } = 1024; // YamlDotNet default; longer keys become explicit '? key' entries
    public string NewLine { get; set; } = Environment.NewLine;
    public bool IndentedSequences { get; set; }        // indent '- ' entries under their key
    public YamlStringStyle StringStyle { get; set; }   // Auto (default), Literal, DoubleQuoted
}
```

```csharp
var yamlOptions = new YamlSerializerOptions
{
    IndentSize = 4,
    EmitDocumentStart = true,
};

var yaml = YamlSerializer.Serialize(person, jsonOptions: null, yamlOptions: yamlOptions);
```

### Configuration ownership

| Concern | Owner |
|---|---|
| Property naming, ordering, ignoring | `JsonSerializerOptions` |
| Custom converters and factories | `JsonSerializerOptions` |
| Null handling, number handling, reference handling | `JsonSerializerOptions` |
| Polymorphism, required members, extension data | `JsonSerializerOptions` |
| IndentSize, document markers, flow style | `YamlSerializerOptions` |
| Scalar resolution schema | `YamlSerializerOptions` |
| Compatibility profile and duplicate-key policy | `YamlSerializerOptions` |

YAML options never mutate or override the supplied `JsonSerializerOptions`, and no JSON setting is
duplicated in `YamlSerializerOptions`.

### Choosing an overload

| Scenario | Recommended overload |
|---|---|
| Default object mapping | `Serialize(value)` / `Deserialize<T>(yaml)` |
| Existing `JsonSerializerOptions` | Pass the options after the value/input |
| Trimming or Native AOT | Pass `JsonTypeInfo<T>` from a generated context |
| Stream I/O with cancellation | Use the matching `SerializeAsync` / `DeserializeAsync` overload |
| UTF-8 bytes | Use `SerializeToUtf8Bytes` / `Deserialize` with `ReadOnlyMemory<byte>` |
| Multiple YAML documents | Use `SerializeDocuments` / `DeserializeDocuments` |
| First document only | Use `DeserializeFirstDocument` |

Invalid or unsupported YAML throws [`YamlSerializationException`](#yaml-errors). JSON mapping errors
remain `JsonException`, and malformed UTF-8 remains `DecoderFallbackException`.

### YAML errors

`YamlSerializationException` exposes source `Line`, `Column`, `EndLine`, and `EndColumn` values when
available. The underlying parser error is retained in `InnerException` for diagnostics, so consumers
do not need to reference YamlDotNet types.

```csharp
try
{
    var model = YamlSerializer.Deserialize<Person>(yaml);
}
catch (YamlSerializationException exception)
{
    Console.WriteLine($"YAML error at {exception.Line}:{exception.Column}: {exception.Message}");
}
```

## Source-generated contracts

Pass the contract you already generate. The context or `JsonTypeInfo<T>` supplies the complete
System.Text.Json contract:

```csharp
[JsonSerializable(typeof(Person))]
internal partial class AppJsonContext : JsonSerializerContext;

var yaml = YamlSerializer.Serialize(person, AppJsonContext.Default.Person);
Person? result = YamlSerializer.Deserialize(yaml, AppJsonContext.Default.Person);
```

Contexts generated in other assemblies work as-is, including their custom converters:

```csharp
var yaml = YamlSerializer.Serialize(model, ThirdPartyJsonContext.Default.Model);
var result = YamlSerializer.Deserialize(yaml, ThirdPartyJsonContext.Default.Model);
```

When an explicit `JsonTypeInfo<T>` is supplied it is used as-is; the serializer does not create a
replacement contract.

## Custom converter support

Because `System.Text.Json` performs all object mapping, existing converters keep working:

```csharp
public sealed class UpperCaseStringConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetString()!.ToUpperInvariant();

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToUpperInvariant());
}

var options = new JsonSerializerOptions { Converters = { new UpperCaseStringConverter() } };
var yaml = YamlSerializer.Serialize(model, options);
```

Verified compatibility (see the test suite): `JsonPropertyName`, `JsonIgnore`,
`JsonPropertyOrder`, `JsonConverter`/`JsonConverterFactory`, `JsonStringEnumConverter`,
`JsonExtensionData`, `JsonRequired`, `JsonConstructor` (record/constructor parameter binding),
`JsonNumberHandling`, `JsonPolymorphic`/`JsonDerivedType`, `PropertyNamingPolicy`,
`DictionaryKeyPolicy`, `DefaultIgnoreCondition`, `PropertyNameCaseInsensitive`,
`UnmappedMemberHandling` and nullable value types. Do not assume universal compatibility for
exotic converter behavior; it is bound by what `JsonSerializer` itself supports.

## Native AOT

The `JsonTypeInfo<T>` overloads are trim and AOT safe:

```csharp
var yaml = YamlSerializer.Serialize(person, AppJsonContext.Default.Person);
var result = YamlSerializer.Deserialize(yaml, AppJsonContext.Default.Person);
```

The reflection based overloads (those accepting `JsonSerializerOptions`) are annotated with
`RequiresUnreferencedCode`/`RequiresDynamicCode` and are not usable in Native AOT.

For AOT applications, publish with reflection based JSON serialization disabled so the linker
proves no reflection fallback is used:

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
  <PublishTrimmed>true</PublishTrimmed>
  <JsonSerializerIsReflectionEnabledByDefault>false</JsonSerializerIsReflectionEnabledByDefault>
</PropertyGroup>
```

## YAML scalar handling

`YamlScalarSchema.Core` is the default and implements YAML 1.2.2 Core scalar resolution. Set
`ScalarSchema = YamlScalarSchema.Json` for the YAML 1.2.2 JSON schema (not JSON syntax; YAML
collections and syntax remain available). Its implicit resolution table has no plain-string
fallback: unmatched plain scalars are errors and strings must be quoted or tagged `!!str`.

| YAML input | Core | Json |
|---|---|---|
| `true`, `True`, `false` | boolean | lowercase `true`/`false` are boolean; other forms error |
| `null`, `Null`, `NULL`, `~`, empty | null | lowercase `null` is null; other forms error |
| `42`, `-7`, `+42`, `007` | integer (leading zeros are decimal) | JSON-form integers; `+42` and `007` error |
| `0x1A`, `0o17` | integer | error |
| `1.25`, `1.20`, `1e5`, `5.`, `.5` | number | `1.25`, `1.20`, `1e5`, and `5.` are floats; `.5` errors |
| `"1.20"`, `'true'`, `"null"` | string | string |
| `yes`, `no`, `on`, `off`, `y`, `2026-01-01` | string | error unless quoted or tagged `!!str` |
| `.inf`, `-.inf`, `.nan` | rejected (no JSON number representation) | error (no matching JSON-schema rule) |

Numeric tokens are normalized to valid JSON number syntax without floating-point rounding; integers
retain arbitrary precision. Explicit standard tags validate the scalar against the selected schema,
regardless of quoting style. Under the Json schema, output strings (including object keys) are
quoted so they remain valid strings when read with that schema.

### Kubernetes compatibility

Set `Compatibility = YamlCompatibility.Kubernetes` to use the YAML-to-JSON behavior consumed by
kubectl and the Kubernetes Go libraries. The compatibility corpus is validated against
`sigs.k8s.io/yaml` v1.6.0 and its `go.yaml.in/yaml/v2` parser. This mode adds merge-key resolution,
legacy Kubernetes scalar forms such as `yes`/`no` and octal integers, and Kubernetes-compatible
binary/tag projection. The default remains `YamlCompatibility.Yaml12`; `ScalarSchema` remains
independent and may still be set to `YamlScalarSchema.Core` or `YamlScalarSchema.Json`.

```csharp
var yamlOptions = new YamlSerializerOptions
{
    Compatibility = YamlCompatibility.Kubernetes,
};

var model = YamlSerializer.Deserialize<Deployment>(yaml, jsonOptions: null, yamlOptions);
```

Duplicate-key rejection remains controlled by `DuplicateKeyHandling`; Kubernetes-compatible
permissive last-wins behavior requires `YamlDuplicateKeyHandling.LastWins` explicitly.

### Scalar preservation

With the default Core schema, serialization quotes strings that could be resolved as numbers,
booleans or null. Under the Json schema, every emitted string key and value is quoted because plain
scalars have no implicit string fallback. JSON string values therefore survive round trips exactly:

```csharp
var json = """{"version":"1.20","enabled":"true","count":3}""";
var yaml = YamlSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(json));
// version: '1.20'
// enabled: 'true'
// count: 3
```

## Supported YAML subset

Supported: block and flow mappings and sequences, plain/quoted/block scalars, comments (ignored),
explicit keys (`? key : value`), acyclic anchors and aliases (expanded, with an expansion budget
against "billion laughs"), explicit document start (`---`), multiple documents (via the dedicated
APIs), and the JSON-representable standard tags `!!str`, `!!null`, `!!bool`, `!!int`, `!!float`,
`!!seq`, and `!!map`.

The default `YamlScalarSchema.Core` follows the YAML 1.2 core schema. Conformance against the
official yaml-test-suite is measured in the repository's test suite.

Invalid or unsupported YAML throws `YamlSerializationException` with source line/column details
when available. The original parser error is available as `InnerException` for diagnostics, but
consumers do not need to reference YamlDotNet.

Explicitly rejected with a descriptive error (including line/column where possible):

- Complex mapping keys (sequences/mappings used as keys)
- Duplicate YAML mapping keys, including keys that differ textually but have the same YAML tag and canonical value
- Scalar keys that collide after projection to JSON property names; duplicate JSON object property names are also rejected during serialization
- Custom tags and tags without a JSON mapping, including `!!set`, `!!omap`, `!!pairs`, and `!!merge`. `!!binary` and `!!timestamp` are projected in Kubernetes compatibility mode.
- Plain `<<` is an ordinary key in the default YAML 1.2 mode. It is resolved as a merge key only in `YamlCompatibility.Kubernetes`. Quoted or `!!str`-tagged `<<` remains an ordinary string key in both modes. `!!merge` is rejected.
- Core-schema special floats `.inf`/`.nan` (no JSON number representation)
- Cyclic aliases (JSON has no cyclic graph representation)
- Multiple documents in a single `Deserialize` call (use `DeserializeFirstDocument` or
  `DeserializeDocuments`)
- Version directives outside the selected profile (`1.2` for YAML 1.2 mode; `1.1` or `1.2` for Kubernetes mode)
- JSON materialization uses the depth configured by `JsonSerializerOptions`; alias replay and active anchor buffering each have internal event safety caps.

There is no document-count or input-byte cap. Applications handling untrusted input should bound
the input stream at the hosting layer.

## Multi document streams

```csharp
// One .NET value per document.
List<Person?> people = YamlSerializer.DeserializeDocuments(yamlText, AppJsonContext.Default.Person);

// Only the first document.
Person? first = YamlSerializer.DeserializeFirstDocument(yamlText, AppJsonContext.Default.Person);

// Every document is emitted with an explicit '---' marker.
string stream = YamlSerializer.SerializeDocuments([a, b, c], AppJsonContext.Default.Person);
```

Reflection mode is also supported:

```csharp
List<Person?> people = YamlSerializer.DeserializeDocuments<Person>(yamlText, jsonOptions);
Person? first = YamlSerializer.DeserializeFirstDocument<Person>(yamlText, jsonOptions);
string stream = YamlSerializer.SerializeDocuments(people, jsonOptions);
```

Multi-document deserialization also accepts streams and UTF-8 bytes:

```csharp
using var input = File.OpenRead("documents.yaml");
List<Person?> fromStream = YamlSerializer.DeserializeDocuments(input, AppJsonContext.Default.Person);

byte[] utf8 = File.ReadAllBytes("documents.yaml");
List<Person?> fromBytes = YamlSerializer.DeserializeDocuments(utf8, AppJsonContext.Default.Person);

input.Position = 0;
List<Person?> fromAsync = await YamlSerializer.DeserializeDocumentsAsync(
    input,
    AppJsonContext.Default.Person,
    cancellationToken: ct);
```

## Streams

```csharp
using var file = File.OpenRead("config.yaml");
var config = YamlSerializer.Deserialize(file, ConfigJsonContext.Default.Config);

using var output = File.Create("out.yaml");
YamlSerializer.Serialize(output, config, ConfigJsonContext.Default.Config);
```

Asynchronous variants perform stream I/O asynchronously and honor a
`CancellationToken` during I/O and YAML token conversion. `System.Text.Json` object serialization
and JSON object materialization remain synchronous CPU work:

```csharp
using var file = File.OpenRead("config.yaml");
var config = await YamlSerializer.DeserializeAsync(file, ConfigJsonContext.Default.Config, cancellationToken: ct);

using var output = File.Create("out.yaml");
await YamlSerializer.SerializeAsync(output, config, ConfigJsonContext.Default.Config, cancellationToken: ct);
```

UTF-8 bytes and `IBufferWriter<byte>` sinks are also supported, mirroring
`System.Text.Json`'s API shape. Deserialization from bytes decodes incrementally (no
whole-input UTF-16 string), skips a leading UTF-8 byte order mark, and rejects malformed UTF-8:

```csharp
IBufferWriter<byte> buffer = ...;
YamlSerializer.Serialize(buffer, config, ConfigJsonContext.Default.Config);

byte[] yamlBytes = Encoding.UTF8.GetBytes(yamlText);
var config = YamlSerializer.Deserialize(yamlBytes, ConfigJsonContext.Default.Config);
var config2 = await YamlSerializer.DeserializeAsync(yamlBytes, ConfigJsonContext.Default.Config, cancellationToken: ct);
```

## Known limitations

- Comments and YAML formatting (quoting styles, indentation, anchors) are not preserved on round
  trips: the JSON data model that bridges YAML to .NET objects has no slot for them, and the
  specification assigns comments no data meaning. Structural fidelity is covered by the
  conformance suite; a comment-preserving rewrite API would be a separate, non-JSON tool.
- A small number of yaml-test-suite cases deviate from the upstream YamlDotNet scanner (tab
  handling, some block scalar chomping edge cases); each is named and skipped with a reason in
  the conformance suite.
- Intermediate JSON is buffered; the reflection based overloads need runtime reflection.
- YamlDotNet's emitter escapes some non-ASCII scalars (for example emoji) using double quoted
  escapes; the values still round trip exactly.
- Block sequences under a mapping key are emitted at the parent indentation level
  (YamlDotNet's default), which is valid YAML but visually "indentless".

## Performance considerations

The pipeline is `object → JSON (System.Text.Json) → YAML (token bridge)`. JSON and YAML output use
pooled buffers, and `IBufferWriter<byte>` serialization writes UTF-8 directly to the caller's
writer. Pre-size reusable buffer writers when possible: initial capacity growth belongs to the
caller and is included in cold-sink benchmarks. String and single-document stream serialization
stage the complete document before returning or writing it. Multi-document streams write each
converted document directly without an intermediate returned `byte[]`.

Deserialization decodes UTF-8 incrementally and does not materialize the entire input as a UTF-16
string. Async stream overloads still stage UTF-8 input because the YAML scanner needs to revisit it.
For large scalar values, YamlDotNet's scanner remains the dominant allocation source.

Prefer source-generated `JsonTypeInfo<T>` contracts for trimming and Native AOT, and prefer
asynchronous APIs when stream I/O or cancellation matters. Benchmark methodology, historical
results, and the run command are in [benchmarks/README.md](benchmarks/README.md).

## Building from source

```sh
dotnet build SVCSystems.Text.Json.Yaml.slnx
dotnet run --project tests/SVCSystems.Text.Json.Yaml.Tests -c Debug
dotnet test  # uses the Microsoft.Testing.Platform runner (configured in global.json)
dotnet pack src/SVCSystems.Text.Json.Yaml -c Release
```

Native AOT validation:

```sh
dotnet publish tests/SVCSystems.Text.Json.Yaml.AotTests -c Release -r linux-x64 -o artifacts/aot-tests
./artifacts/aot-tests/SVCSystems.Text.Json.Yaml.AotTests
```

The AOT harness validates generated local and external contexts, custom converters, and buffer and
byte APIs. The xUnit Native AOT suite used by CI additionally validates public YAML exception
translation and asynchronous cancellation behavior with reflection-based JSON serialization disabled.

## Contributing

This repository uses **[Conventional Commits](https://www.conventionalcommits.org/)**:
[semantic-release](https://semantic-release.gitbook.io/semantic-release/) derives the package
version and changelog from commit messages, and pull request titles are linted against the
convention. Use `feat:`, `fix:`, `docs:`, `chore:` and similar prefixes.

Public API changes must be recorded in `src/SVCSystems.Text.Json.Yaml/PublicAPI.Unshipped.txt`.
The public API analyzer checks the baseline during builds. Package validation runs during
`dotnet pack` and checks package and target-framework consistency. No released-package API
compatibility baseline is enforced while the library is in alpha.

## License

MIT. Portions adapted from [YamlDotNet.System.Text.Json](https://github.com/IvanJosipovic/YamlDotNet.System.Text.Json).
