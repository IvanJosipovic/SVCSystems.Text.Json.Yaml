using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SVCSystems.Text.Json.Yaml.Internal;
using YamlDotNet.Core;

namespace SVCSystems.Text.Json.Yaml;

/// <summary>
/// Serializes and deserializes YAML using the System.Text.Json serialization infrastructure.
/// </summary>
/// <remarks>
/// The <see cref="YamlSerializer"/> reuses the existing System.Text.Json serialization engine for
/// all .NET object mapping. Serialization goes through <see cref="JsonSerializer"/> (either
/// reflection based with <see cref="JsonSerializerOptions"/>, or metadata based with a
/// <see cref="JsonTypeInfo{T}"/> from a source generated <see cref="JsonSerializerContext"/>),
/// and the resulting JSON token stream is converted to and from YAML events. YamlDotNet is used
/// internally to parse and emit YAML but is otherwise an implementation detail and does not leak
/// into the public API.
/// <para>
/// The supported YAML surface is the YAML 1.2.2 JSON-representable profile: Core and JSON scalar
/// schemas, scalar mapping keys, supported standard tags, multiple documents (via the dedicated
/// APIs), and acyclic anchors and aliases. The Kubernetes compatibility profile additionally
/// supports the YAML-to-JSON behavior consumed by kubectl. Custom tags, complex mapping keys,
/// and cyclic aliases are rejected when they cannot be represented by JSON.
/// </para>
/// <para>
/// The reflection based overloads (those accepting <see cref="JsonSerializerOptions"/>) require
/// unrestricted reflection and are not compatible with Native AOT or trimming. Use the overloads
/// accepting a <see cref="JsonTypeInfo{T}"/> for Native AOT.
/// </para>
/// All methods are thread safe and do not maintain any internal state.
/// </remarks>
/// <example>
/// <code>
/// var person = new Person { Name = "John", Age = 30 };
/// string yaml = YamlSerializer.Serialize(person);
/// Person? result = YamlSerializer.Deserialize&lt;Person&gt;(yaml);
/// </code>
/// </example>
public static partial class YamlSerializer
{
    /// <summary>A non-seekable UTF-8 prefix adapter that leaves its source stream open.</summary>
    private sealed class PrefixStream(Stream inner, byte[] prefix) : Stream
    {
        private int _prefixOffset;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_prefixOffset < prefix.Length)
            {
                var length = Math.Min(count, prefix.Length - _prefixOffset);
                prefix.AsSpan(_prefixOffset, length).CopyTo(buffer.AsSpan(offset, length));
                _prefixOffset += length;
                return length;
            }

            return inner.Read(buffer, offset, count);
        }

        public override int Read(Span<byte> buffer)
        {
            if (_prefixOffset < prefix.Length)
            {
                var length = Math.Min(buffer.Length, prefix.Length - _prefixOffset);
                prefix.AsSpan(_prefixOffset, length).CopyTo(buffer);
                _prefixOffset += length;
                return length;
            }

            return inner.Read(buffer);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_prefixOffset < prefix.Length)
            {
                var length = Math.Min(buffer.Length, prefix.Length - _prefixOffset);
                prefix.AsMemory(_prefixOffset, length).CopyTo(buffer);
                _prefixOffset += length;
                return ValueTask.FromResult(length);
            }

            return inner.ReadAsync(buffer, cancellationToken);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            // The serializer does not own the caller's stream.
            base.Dispose(disposing);
        }
    }

    #region Serialization

    /// <summary>
    /// Serializes the specified value to a YAML string.
    /// </summary>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object serialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <returns>A YAML representation of the value.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static string Serialize<T>(T value, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                JsonSerializer.Serialize(writer, value, jsonOptions);
            }

            return JsonToYamlConverter.ConvertToString(buffer.WrittenSpan, yamlOptions);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value to a YAML string using the provided System.Text.Json contract.
    /// </summary>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <returns>A YAML representation of the value.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="jsonTypeInfo"/> is null.</exception>
    public static string Serialize<T>(T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                JsonSerializer.Serialize(writer, value, jsonTypeInfo);
            }

            return JsonToYamlConverter.ConvertToString(buffer.WrittenSpan, yamlOptions);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value to UTF-8 encoded YAML bytes.
    /// </summary>
    /// <remarks>
    /// Mirrors <see cref="JsonSerializer.SerializeToUtf8Bytes{TValue}(TValue, JsonSerializerOptions)"/> for YAML.
    /// </remarks>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object serialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <returns>A UTF-8 encoded YAML representation of the value.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static byte[] SerializeToUtf8Bytes<T>(T value, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                JsonSerializer.Serialize(writer, value, jsonOptions);
            }

            return JsonToYamlConverter.ConvertToUtf8Bytes(buffer.WrittenSpan, yamlOptions);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value to UTF-8 encoded YAML bytes using the provided System.Text.Json contract.
    /// </summary>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <returns>A UTF-8 encoded YAML representation of the value.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="jsonTypeInfo"/> is null.</exception>
    public static byte[] SerializeToUtf8Bytes<T>(T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                JsonSerializer.Serialize(writer, value, jsonTypeInfo);
            }

            return JsonToYamlConverter.ConvertToUtf8Bytes(buffer.WrittenSpan, yamlOptions);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value as YAML to the provided stream using the provided System.Text.Json contract.
    /// </summary>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="stream">The stream to write YAML to. The stream is not closed or disposed.</param>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    public static void Serialize<T>(Stream stream, T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        // The YAML document is encoded into pooled UTF-8 buffers and written with a single call,
        // mirroring SerializeAsync (batched write) instead of chunked streaming.
        var jsonBuffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(writer, value, jsonTypeInfo);
            }

            var yamlBuffer = new PooledBufferWriter();

            try
            {
                // The emitter's characters are UTF-8 encoded straight into pooled buffers, with
                // no intermediate StreamWriter char buffer.
                JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, yamlBuffer, yamlOptions);

                stream.Write(yamlBuffer.WrittenSpan);
            }
            finally
            {
                yamlBuffer.Dispose();
            }
        }
        finally
        {
            jsonBuffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value as YAML to the provided stream.
    /// </summary>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="stream">The stream to write YAML to. The stream is not closed or disposed.</param>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object serialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static void Serialize<T>(Stream stream, T value, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var jsonBuffer = new PooledBufferWriter();

        try
        {
            using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(jsonWriter, value, jsonOptions);
            }

            var yamlBuffer = new PooledBufferWriter();

            try
            {
                JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, yamlBuffer, yamlOptions);

                stream.Write(yamlBuffer.WrittenSpan);
            }
            finally
            {
                yamlBuffer.Dispose();
            }
        }
        finally
        {
            jsonBuffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value as YAML into the provided <see cref="IBufferWriter{T}"/>
    /// using the provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// The YAML is UTF-8 encoded directly into the buffers supplied by the writer; the writer is
    /// neither closed nor disposed, and is left positioned after the written bytes. Object
    /// serialization still stages the intermediate JSON token stream in pooled buffers.
    /// </remarks>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="writer">The buffer writer to write UTF-8 encoded YAML to.</param>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="writer"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    public static void Serialize<T>(IBufferWriter<byte> writer, T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var jsonBuffer = new PooledBufferWriter();

        try
        {
            using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(jsonWriter, value, jsonTypeInfo);
            }

            JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, writer, yamlOptions);
        }
        finally
        {
            jsonBuffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes multiple values as a multi document YAML stream. Every document is emitted with
    /// an explicit document start marker (<c>---</c>) so the stream unambiguously contains one
    /// document per value.
    /// </summary>
    /// <typeparam name="T">The type of the values to serialize.</typeparam>
    /// <param name="values">The values to serialize, in stream order.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting. <see cref="YamlSerializerOptions.EmitDocumentStart"/> is forced to <see langword="true"/>.</param>
    /// <returns>A multi document YAML stream.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="values"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    public static string SerializeDocuments<T>(IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var documentOptions = (yamlOptions ?? new YamlSerializerOptions()).Clone();
        documentOptions.EmitDocumentStart = true;

        var result = new StringBuilder();

        foreach (var value in values)
        {
            var buffer = new PooledBufferWriter();

            try
            {
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    JsonSerializer.Serialize(writer, value, jsonTypeInfo);
                }

                result.Append(JsonToYamlConverter.ConvertToString(buffer.WrittenSpan, documentOptions));
            }
            finally
            {
                buffer.Dispose();
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// Serializes multiple values as a multi document YAML stream using reflection based JSON metadata.
    /// </summary>
    /// <typeparam name="T">The type of the values to serialize.</typeparam>
    /// <param name="values">The values to serialize, in stream order.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object serialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <returns>A multi document YAML stream.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static string SerializeDocuments<T>(IEnumerable<T> values, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(values);

        var documentOptions = (yamlOptions ?? new YamlSerializerOptions()).Clone();
        documentOptions.EmitDocumentStart = true;

        var result = new StringBuilder();

        foreach (var value in values)
        {
            var buffer = new PooledBufferWriter();

            try
            {
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    JsonSerializer.Serialize(writer, value, jsonOptions);
                }

                result.Append(JsonToYamlConverter.ConvertToString(buffer.WrittenSpan, documentOptions));
            }
            finally
            {
                buffer.Dispose();
            }
        }

        return result.ToString();
    }

    /// <summary>Serializes multiple values as documents to a UTF-8 stream using a JSON contract.</summary>
    public static void SerializeDocuments<T>(Stream stream, IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        SerializeDocumentsToStream(stream, values, jsonTypeInfo, yamlOptions, default);
    }

    /// <summary>Serializes multiple values as documents to a UTF-8 stream using reflection based JSON metadata.</summary>
    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code.")]
    public static void SerializeDocuments<T>(Stream stream, IEnumerable<T> values, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(values);

        SerializeDocumentsToStream(stream, values, jsonOptions, yamlOptions, default);
    }

    /// <summary>Serializes multiple values as documents to an UTF-8 buffer using a JSON contract.</summary>
    public static void SerializeDocuments<T>(IBufferWriter<byte> writer, IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        SerializeDocumentsToWriter(writer, values, jsonTypeInfo, yamlOptions, default);
    }

    /// <summary>Asynchronously serializes multiple values as documents to a UTF-8 stream using a JSON contract.</summary>
    public static async Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        var documentOptions = (yamlOptions ?? new YamlSerializerOptions()).Clone();
        documentOptions.EmitDocumentStart = true;
        var yamlBuffer = new PooledBufferWriter();
        try
        {
            foreach (var value in values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var jsonBuffer = new PooledBufferWriter();
                using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
                {
                    JsonSerializer.Serialize(jsonWriter, value, jsonTypeInfo);
                }

                yamlBuffer.Clear();
                JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, yamlBuffer, documentOptions, cancellationToken);
                await stream.WriteAsync(yamlBuffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            yamlBuffer.Dispose();
        }
    }

    /// <summary>Asynchronously serializes multiple values as documents to a UTF-8 stream using reflection based JSON metadata.</summary>
    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code.")]
    public static async Task SerializeDocumentsAsync<T>(Stream stream, IEnumerable<T> values, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(values);
        var documentOptions = (yamlOptions ?? new YamlSerializerOptions()).Clone();
        documentOptions.EmitDocumentStart = true;
        var yamlBuffer = new PooledBufferWriter();
        try
        {
            foreach (var value in values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var jsonBuffer = new PooledBufferWriter();
                using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
                {
                    JsonSerializer.Serialize(jsonWriter, value, jsonOptions);
                }

                yamlBuffer.Clear();
                JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, yamlBuffer, documentOptions, cancellationToken);
                await stream.WriteAsync(yamlBuffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            yamlBuffer.Dispose();
        }
    }

    #endregion

    #region Deserialization

    /// <summary>
    /// Deserializes a YAML string into an instance of type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="yaml">The YAML string to deserialize.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object deserialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yaml"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static T? Deserialize<T>(string yaml, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(yaml);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(yaml, yamlOptions);
                    YamlToJsonConverter.Convert(parser, writer, yamlOptions);
                });
            }

            return JsonSerializer.Deserialize<T>(buffer.WrittenSpan, jsonOptions);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes a YAML string into an instance of type <typeparamref name="T"/> using the provided System.Text.Json contract.
    /// </summary>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="yaml">The YAML string to deserialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yaml"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    public static T? Deserialize<T>(string yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(yaml, yamlOptions);
                    YamlToJsonConverter.Convert(parser, writer, yamlOptions);
                });
            }

            return JsonSerializer.Deserialize(buffer.WrittenSpan, jsonTypeInfo);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes the first document of a YAML stream into an instance of type
    /// <typeparamref name="T"/>. Any further documents in the stream are ignored.
    /// </summary>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="yaml">The YAML stream to deserialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the first document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yaml"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid or uses unsupported YAML features.</exception>
    public static T? DeserializeFirstDocument<T>(string yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(yaml, yamlOptions);

                    if (!YamlToJsonConverter.ConvertNextDocument(parser, writer, yamlOptions))
                    {
                        throw new YamlException("The YAML input does not contain a document.");
                    }
                });
            }

            return JsonSerializer.Deserialize(buffer.WrittenSpan, jsonTypeInfo);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>Deserializes the first YAML document from a UTF-8 stream.</summary>
    public static T? DeserializeFirstDocument<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        return DeserializeFirstDocumentCore(CreateStrictUtf8StreamReader(stream), jsonTypeInfo, yamlOptions, default);
    }

    /// <summary>Deserializes the first YAML document from a UTF-8 stream.</summary>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code.")]
    public static T? DeserializeFirstDocument<T>(Stream stream, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return DeserializeFirstDocumentCore<T>(CreateStrictUtf8StreamReader(stream), jsonOptions, yamlOptions, default);
    }

    /// <summary>
    /// Deserializes a YAML stream into an instance of type <typeparamref name="T"/> using the provided System.Text.Json contract.
    /// </summary>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="stream">The stream to read YAML from. The stream is not closed or disposed.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    /// <exception cref="DecoderFallbackException">Thrown when the stream contains malformed UTF-8.</exception>
    public static T? Deserialize<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                using var reader = CreateStrictUtf8StreamReader(stream);
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(reader, yamlOptions);
                    YamlToJsonConverter.Convert(parser, writer, yamlOptions);
                });
            }

            return JsonSerializer.Deserialize(buffer.WrittenSpan, jsonTypeInfo);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes a YAML stream read from the provided stream into an instance of type
    /// <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="stream">The stream to read YAML from. The stream is not closed or disposed.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object deserialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    /// <exception cref="DecoderFallbackException">Thrown when the stream contains malformed UTF-8.</exception>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static T? Deserialize<T>(Stream stream, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                using var reader = CreateStrictUtf8StreamReader(stream);
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(reader, yamlOptions);
                    YamlToJsonConverter.Convert(parser, writer, yamlOptions);
                });
            }

            return JsonSerializer.Deserialize<T>(buffer.WrittenSpan, jsonOptions);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes UTF-8 encoded YAML bytes into an instance of type <typeparamref name="T"/>.
    /// </summary>
    /// <remarks>
    /// The bytes are decoded incrementally into characters as the YAML parser pulls them, so no
    /// whole input UTF-16 string is materialized. A leading UTF-8 byte order mark is skipped;
    /// malformed UTF-8 is rejected.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="utf8Yaml">The UTF-8 encoded YAML to deserialize. The input is not modified.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object deserialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    /// <exception cref="DecoderFallbackException">Thrown when the input contains malformed UTF-8.</exception>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static T? Deserialize<T>(ReadOnlyMemory<byte> utf8Yaml, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        return Deserialize<T>(utf8Yaml.Span, jsonOptions, yamlOptions);
    }

    /// <summary>
    /// Deserializes UTF-8 encoded YAML bytes into an instance of type <typeparamref name="T"/>
    /// using the provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// The bytes are decoded incrementally into characters as the YAML parser pulls them, so no
    /// whole input UTF-16 string is materialized. A leading UTF-8 byte order mark is skipped;
    /// malformed UTF-8 is rejected.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="utf8Yaml">The UTF-8 encoded YAML to deserialize. The input is not modified.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    /// <exception cref="DecoderFallbackException">Thrown when the input contains malformed UTF-8.</exception>
    public static T? Deserialize<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        return Deserialize(new ReadOnlySequence<byte>(utf8Yaml), jsonTypeInfo, yamlOptions);
    }

    /// <summary>
    /// Deserializes UTF-8 encoded YAML bytes into an instance of type <typeparamref name="T"/>.
    /// </summary>
    /// <remarks>
    /// The bytes are decoded incrementally into characters as the YAML parser pulls them, so no
    /// whole input UTF-16 string is materialized. A leading UTF-8 byte order mark is skipped;
    /// malformed UTF-8 is rejected.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="utf8Yaml">The UTF-8 encoded YAML to deserialize. The input is not modified.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object deserialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    /// <exception cref="DecoderFallbackException">Thrown when the input contains malformed UTF-8.</exception>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static T? Deserialize<T>(ReadOnlySpan<byte> utf8Yaml, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        // The input span is staged in a pooled buffer (the YAML scanner reads the input more than
        // once, and a span cannot be re-read), then decoded incrementally.
        var staging = new PooledBufferWriter();
        var buffer = new PooledBufferWriter();

        try
        {
            var span = staging.GetSpan(utf8Yaml.Length);
            utf8Yaml.CopyTo(span);
            staging.Advance(utf8Yaml.Length);

            using (var writer = new Utf8JsonWriter(buffer))
            {
                using var reader = new SequenceTextReader(staging.WrittenMemory);
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(reader, yamlOptions);
                    YamlToJsonConverter.Convert(parser, writer, yamlOptions);
                });
            }

            return JsonSerializer.Deserialize<T>(buffer.WrittenSpan, jsonOptions);
        }
        finally
        {
            staging.Dispose();
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes UTF-8 encoded YAML bytes into an instance of type <typeparamref name="T"/>
    /// using the provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// The bytes are decoded incrementally into characters as the YAML parser pulls them, so no
    /// whole input UTF-16 string is materialized. A leading UTF-8 byte order mark is skipped.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="utf8Yaml">The UTF-8 encoded YAML to deserialize. The input is not modified.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>An instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    public static T? Deserialize<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
        => Deserialize(utf8Yaml, jsonTypeInfo, yamlOptions, default);

    private static T? Deserialize<T>(
        ReadOnlySequence<byte> utf8Yaml,
        JsonTypeInfo<T> jsonTypeInfo,
        YamlSerializerOptions? yamlOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        cancellationToken.ThrowIfCancellationRequested();

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                using var reader = new SequenceTextReader(utf8Yaml, cancellationToken);
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(reader, yamlOptions);
                    YamlToJsonConverter.Convert(parser, writer, yamlOptions, cancellationToken);
                });
            }

            return JsonSerializer.Deserialize(buffer.WrittenSpan, jsonTypeInfo);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes all documents of a YAML stream. One .NET value is produced per document.
    /// </summary>
    /// <typeparam name="T">The type of the values to deserialize.</typeparam>
    /// <param name="yaml">The YAML stream to deserialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <returns>The deserialized documents, in stream order. An empty stream produces an empty list.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yaml"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid or uses unsupported YAML features.</exception>
    public static List<T?> DeserializeDocuments<T>(string yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        using var reader = new StringReader(yaml);
        return DeserializeDocumentsCore(reader, jsonTypeInfo, yamlOptions, default);
    }

    /// <summary>Deserializes the first document of a YAML stream using reflection based JSON metadata.</summary>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid or unsupported.</exception>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static T? DeserializeFirstDocument<T>(string yaml, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(yaml);

        var buffer = new PooledBufferWriter();

        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                TranslateYamlExceptions(() =>
                {
                    var parser = CreateParser(yaml, yamlOptions);
                    if (!YamlToJsonConverter.ConvertNextDocument(parser, writer, yamlOptions))
                    {
                        throw new YamlException("The YAML input does not contain a document.");
                    }
                });
            }

            return JsonSerializer.Deserialize<T>(buffer.WrittenSpan, jsonOptions);
        }
        finally
        {
            buffer.Dispose();
        }
    }

    /// <summary>Deserializes all documents of a YAML stream using reflection based JSON metadata.</summary>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid or unsupported.</exception>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static List<T?> DeserializeDocuments<T>(string yaml, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(yaml);

        using var reader = new StringReader(yaml);
        return DeserializeDocumentsCore<T>(reader, jsonOptions, yamlOptions, default);
    }

    /// <summary>Deserializes all YAML documents from the specified input.</summary>
    public static List<T?> DeserializeDocuments<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        using var reader = CreateStrictUtf8StreamReader(stream);
        return DeserializeDocumentsCore(reader, jsonTypeInfo, yamlOptions, default);
    }

    /// <summary>Deserializes all YAML documents from the specified input.</summary>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static List<T?> DeserializeDocuments<T>(Stream stream, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = CreateStrictUtf8StreamReader(stream);
        return DeserializeDocumentsCore<T>(reader, jsonOptions, yamlOptions, default);
    }

    /// <summary>Deserializes all YAML documents from the specified input.</summary>
    public static List<T?> DeserializeDocuments<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        using var reader = new SequenceTextReader(utf8Yaml);
        return DeserializeDocumentsCore(reader, jsonTypeInfo, yamlOptions, default);
    }

    /// <summary>Deserializes all YAML documents from the specified input.</summary>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static List<T?> DeserializeDocuments<T>(ReadOnlyMemory<byte> utf8Yaml, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions)
    {
        using var reader = new SequenceTextReader(utf8Yaml);
        return DeserializeDocumentsCore<T>(reader, jsonOptions, yamlOptions, default);
    }

    /// <summary>Deserializes all YAML documents from the specified input.</summary>
    public static List<T?> DeserializeDocuments<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        using var reader = new SequenceTextReader(utf8Yaml);
        return DeserializeDocumentsCore(reader, jsonTypeInfo, yamlOptions, default);
    }

    #endregion

    #region Asynchronous APIs

    /// <summary>
    /// Serializes the specified value as YAML to the provided stream asynchronously using the
    /// provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// The stream write is asynchronous and honors <paramref name="cancellationToken"/>. Object
    /// serialization is synchronous CPU work; YAML conversion checks cancellation while processing
    /// tokens, and the stream write honors the token as well.
    /// </remarks>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="stream">The stream to write YAML to. The stream is not closed or disposed.</param>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <param name="cancellationToken">A token that cancels the stream write.</param>
    /// <returns>A task that completes when the YAML has been written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    public static async Task SerializeAsync<T>(Stream stream, T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var jsonBuffer = new PooledBufferWriter();

        try
        {
            using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(jsonWriter, value, jsonTypeInfo);
            }

            var yamlBuffer = new PooledBufferWriter();

            try
            {
                JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, yamlBuffer, yamlOptions, cancellationToken);

                await stream.WriteAsync(yamlBuffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                yamlBuffer.Dispose();
            }
        }
        finally
        {
            jsonBuffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value as YAML to the provided stream asynchronously.
    /// </summary>
    /// <remarks>
    /// The stream write is asynchronous and honors <paramref name="cancellationToken"/>. Object
    /// serialization is synchronous CPU work; YAML conversion checks cancellation while processing
    /// tokens, and the stream write honors the token as well.
    /// </remarks>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="stream">The stream to write YAML to. The stream is not closed or disposed.</param>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object serialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <param name="cancellationToken">A token that cancels the stream write.</param>
    /// <returns>A task that completes when the YAML has been written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static async Task SerializeAsync<T>(Stream stream, T value, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var jsonBuffer = new PooledBufferWriter();

        try
        {
            using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(jsonWriter, value, jsonOptions);
            }

            var yamlBuffer = new PooledBufferWriter();

            try
            {
                JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, yamlBuffer, yamlOptions, cancellationToken);

                await stream.WriteAsync(yamlBuffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                yamlBuffer.Dispose();
            }
        }
        finally
        {
            jsonBuffer.Dispose();
        }
    }

    /// <summary>
    /// Serializes the specified value as YAML into the provided <see cref="IBufferWriter{T}"/>
    /// asynchronously using the provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// Writing to an <see cref="IBufferWriter{T}"/> is synchronous CPU work; the method completes
    /// synchronously (the returned task is already completed) and
    /// <paramref name="cancellationToken"/> is checked before serialization begins.
    /// </remarks>
    /// <typeparam name="T">The type of the value to serialize.</typeparam>
    /// <param name="writer">The buffer writer to write UTF-8 encoded YAML to.</param>
    /// <param name="value">The value to serialize.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML formatting.</param>
    /// <param name="cancellationToken">A token checked before serialization begins.</param>
    /// <returns>A task that completes when the YAML has been written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="writer"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    public static Task SerializeAsync<T>(IBufferWriter<byte> writer, T value, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var jsonBuffer = new PooledBufferWriter();

        try
        {
            using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(jsonWriter, value, jsonTypeInfo);
            }

            JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, writer, yamlOptions, cancellationToken);
        }
        finally
        {
            jsonBuffer.Dispose();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Deserializes a YAML stream into an instance of type <typeparamref name="T"/> using the
    /// provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// The stream read is asynchronous and honors <paramref name="cancellationToken"/>. YAML
    /// parsing and conversion are synchronous CPU work performed after the stream has been read,
    /// with cancellation checked throughout token processing. JSON object deserialization remains
    /// synchronous and is not independently cancellable.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="stream">The stream to read YAML from. The stream is not closed or disposed.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <param name="cancellationToken">A token that cancels the stream read.</param>
    /// <returns>A task that completes with an instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    public static async Task<T?> DeserializeAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        // The UTF-8 input is staged in pooled buffers (the YAML scanner reads the input more than
        // once) and decoded incrementally into characters as the parser pulls them; no whole
        // input UTF-16 string is materialized. A leading UTF-8 byte order mark is skipped by the
        // reader, matching the previous decoded-BOM handling.
        var yamlBuffer = new PooledBufferWriter();

        try
        {
            await stream.CopyToAsync(new PooledBufferStream(yamlBuffer), cancellationToken).ConfigureAwait(false);

            var buffer = new PooledBufferWriter();

            try
            {
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    using var reader = new SequenceTextReader(yamlBuffer.WrittenMemory, cancellationToken);
                    TranslateYamlExceptions(() =>
                    {
                        var parser = CreateParser(reader, yamlOptions);
                        YamlToJsonConverter.Convert(parser, writer, yamlOptions, cancellationToken);
                    });
                }

                return JsonSerializer.Deserialize(buffer.WrittenSpan, jsonTypeInfo);
            }
            finally
            {
                buffer.Dispose();
            }
        }
        finally
        {
            yamlBuffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes a YAML stream read from the provided stream asynchronously into an instance
    /// of type <typeparamref name="T"/>.
    /// </summary>
    /// <remarks>
    /// The stream read is asynchronous and honors <paramref name="cancellationToken"/>. YAML
    /// parsing and conversion are synchronous CPU work performed after the stream has been read,
    /// with cancellation checked throughout token processing. JSON object deserialization remains
    /// synchronous and is not independently cancellable.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="stream">The stream to read YAML from. The stream is not closed or disposed.</param>
    /// <param name="jsonOptions">The <see cref="JsonSerializerOptions"/> controlling .NET object deserialization.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <param name="cancellationToken">A token that cancels the stream read.</param>
    /// <returns>A task that completes with an instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static async Task<T?> DeserializeAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var yamlBuffer = new PooledBufferWriter();

        try
        {
            await stream.CopyToAsync(new PooledBufferStream(yamlBuffer), cancellationToken).ConfigureAwait(false);

            var buffer = new PooledBufferWriter();

            try
            {
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    using var reader = new SequenceTextReader(yamlBuffer.WrittenMemory, cancellationToken);
                    TranslateYamlExceptions(() =>
                    {
                        var parser = CreateParser(reader, yamlOptions);
                        YamlToJsonConverter.Convert(parser, writer, yamlOptions, cancellationToken);
                    });
                }

                return JsonSerializer.Deserialize<T>(buffer.WrittenSpan, jsonOptions);
            }
            finally
            {
                buffer.Dispose();
            }
        }
        finally
        {
            yamlBuffer.Dispose();
        }
    }

    /// <summary>
    /// Deserializes UTF-8 encoded YAML bytes into an instance of type <typeparamref name="T"/>
    /// using the provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// Parsing UTF-8 bytes is synchronous CPU work; the method completes synchronously (the
    /// returned task is already completed) and <paramref name="cancellationToken"/> is checked
    /// before parsing begins. See the synchronous overload for the byte input semantics.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="utf8Yaml">The UTF-8 encoded YAML to deserialize. The input is not modified.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <param name="cancellationToken">A token checked before parsing begins.</param>
    /// <returns>A task that completes with an instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    public static Task<T?> DeserializeAsync<T>(ReadOnlyMemory<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        return Task.FromResult(Deserialize(
            new ReadOnlySequence<byte>(utf8Yaml),
            jsonTypeInfo,
            yamlOptions,
            cancellationToken));
    }

    /// <summary>
    /// Deserializes UTF-8 encoded YAML bytes into an instance of type <typeparamref name="T"/>
    /// using the provided System.Text.Json contract.
    /// </summary>
    /// <remarks>
    /// Parsing UTF-8 bytes is synchronous CPU work; the method completes synchronously (the
    /// returned task is already completed) and <paramref name="cancellationToken"/> is checked
    /// before parsing begins. See the synchronous overload for the byte input semantics.
    /// </remarks>
    /// <typeparam name="T">The type of the value to deserialize.</typeparam>
    /// <param name="utf8Yaml">The UTF-8 encoded YAML to deserialize. The input is not modified.</param>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo{T}"/> contract, typically obtained from a source generated <see cref="JsonSerializerContext"/>.</param>
    /// <param name="yamlOptions">The <see cref="YamlSerializerOptions"/> controlling YAML parsing.</param>
    /// <param name="cancellationToken">A token checked before parsing begins.</param>
    /// <returns>A task that completes with an instance of <typeparamref name="T"/> populated from the YAML input.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="YamlSerializationException">Thrown when the YAML is invalid, uses unsupported YAML features, or contains multiple documents.</exception>
    public static Task<T?> DeserializeAsync<T>(ReadOnlySequence<byte> utf8Yaml, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        return Task.FromResult(Deserialize(utf8Yaml, jsonTypeInfo, yamlOptions, cancellationToken));
    }

    /// <summary>Asynchronously deserializes all YAML documents from a stream.</summary>
    public static async Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        var yamlBuffer = new PooledBufferWriter();
        try
        {
            await stream.CopyToAsync(new PooledBufferStream(yamlBuffer), cancellationToken).ConfigureAwait(false);
            using var reader = new SequenceTextReader(yamlBuffer.WrittenMemory, cancellationToken);
            return DeserializeDocumentsCore(reader, jsonTypeInfo, yamlOptions, cancellationToken);
        }
        finally
        {
            yamlBuffer.Dispose();
        }
    }

    /// <summary>Asynchronously deserializes all YAML documents from a stream.</summary>
    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code. Use the overload accepting a JsonTypeInfo<T> for trimming and Native AOT support.")]
    public static async Task<List<T?>> DeserializeDocumentsAsync<T>(Stream stream, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var yamlBuffer = new PooledBufferWriter();
        try
        {
            await stream.CopyToAsync(new PooledBufferStream(yamlBuffer), cancellationToken).ConfigureAwait(false);
            using var reader = new SequenceTextReader(yamlBuffer.WrittenMemory, cancellationToken);
            return DeserializeDocumentsCore<T>(reader, jsonOptions, yamlOptions, cancellationToken);
        }
        finally
        {
            yamlBuffer.Dispose();
        }
    }

    private static void SerializeDocumentsToWriter<T>(
        IBufferWriter<byte> writer,
        IEnumerable<T> values,
        JsonTypeInfo<T> jsonTypeInfo,
        YamlSerializerOptions? yamlOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        var documentOptions = (yamlOptions ?? new YamlSerializerOptions()).Clone();
        documentOptions.EmitDocumentStart = true;

        foreach (var value in values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var jsonBuffer = new PooledBufferWriter();
            using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(jsonWriter, value, jsonTypeInfo);
            }

            JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, writer, documentOptions, cancellationToken);
        }
    }

    private static void SerializeDocumentsToStream<T>(
        Stream stream,
        IEnumerable<T> values,
        JsonTypeInfo<T> jsonTypeInfo,
        YamlSerializerOptions? yamlOptions,
        CancellationToken cancellationToken)
    {
        using var writer = new StreamBufferWriter(stream);
        SerializeDocumentsToWriter(writer, values, jsonTypeInfo, yamlOptions, cancellationToken);
    }

    [RequiresUnreferencedCode("JSON serialization uses reflection and cannot be statically analyzed.")]
    [RequiresDynamicCode("JSON serialization may require dynamic code.")]
    private static void SerializeDocumentsToStream<T>(
        Stream stream,
        IEnumerable<T> values,
        JsonSerializerOptions? jsonOptions,
        YamlSerializerOptions? yamlOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(values);
        var documentOptions = (yamlOptions ?? new YamlSerializerOptions()).Clone();
        documentOptions.EmitDocumentStart = true;
        using var writer = new StreamBufferWriter(stream);

        foreach (var value in values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var jsonBuffer = new PooledBufferWriter();
            using (var jsonWriter = new Utf8JsonWriter(jsonBuffer))
            {
                JsonSerializer.Serialize(jsonWriter, value, jsonOptions);
            }

            JsonToYamlConverter.Convert(jsonBuffer.WrittenSpan, writer, documentOptions, cancellationToken);
        }
    }

    private sealed class StreamBufferWriter(Stream stream) : IBufferWriter<byte>, IDisposable
    {
        private const int DefaultCapacity = 16 * 1024;
        private byte[] _buffer = ArrayPool<byte>.Shared.Rent(DefaultCapacity);

        public void Advance(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _buffer.Length);
            stream.Write(_buffer, 0, count);
        }

        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return _buffer;
        }

        public Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;

        public void Dispose()
        {
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = [];
        }

        private void EnsureCapacity(int sizeHint)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(sizeHint);
            var capacity = Math.Max(DefaultCapacity, sizeHint);
            if (_buffer.Length >= capacity) return;

            var next = ArrayPool<byte>.Shared.Rent(capacity);
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = next;
        }
    }

    private static T? DeserializeFirstDocumentCore<T>(
        TextReader reader,
        JsonTypeInfo<T> jsonTypeInfo,
        YamlSerializerOptions? yamlOptions,
        CancellationToken cancellationToken)
    {
        using (reader)
        {
            var buffer = new PooledBufferWriter();
            try
            {
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    var parser = TranslateYamlExceptions(() => CreateParser(reader, yamlOptions));
                    if (!TranslateYamlExceptions(() => YamlToJsonConverter.ConvertNextDocument(parser, writer, yamlOptions, cancellationToken)))
                    {
                        throw new YamlSerializationException("The YAML input does not contain a document.");
                    }
                }
                return JsonSerializer.Deserialize(buffer.WrittenSpan, jsonTypeInfo);
            }
            finally
            {
                buffer.Dispose();
            }
        }
    }

    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code.")]
    private static T? DeserializeFirstDocumentCore<T>(
        TextReader reader,
        JsonSerializerOptions? jsonOptions,
        YamlSerializerOptions? yamlOptions,
        CancellationToken cancellationToken)
    {
        using (reader)
        {
            var buffer = new PooledBufferWriter();
            try
            {
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    var parser = TranslateYamlExceptions(() => CreateParser(reader, yamlOptions));
                    if (!TranslateYamlExceptions(() => YamlToJsonConverter.ConvertNextDocument(parser, writer, yamlOptions, cancellationToken)))
                    {
                        throw new YamlSerializationException("The YAML input does not contain a document.");
                    }
                }
                return JsonSerializer.Deserialize<T>(buffer.WrittenSpan, jsonOptions);
            }
            finally
            {
                buffer.Dispose();
            }
        }
    }

    private static List<T?> DeserializeDocumentsCore<T>(TextReader reader, JsonTypeInfo<T> jsonTypeInfo, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        var results = new List<T?>();
        var parser = TranslateYamlExceptions(() => CreateParser(reader, yamlOptions));

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var buffer = new PooledBufferWriter();

            try
            {
                bool hasDocument;
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    hasDocument = TranslateYamlExceptions(() =>
                        YamlToJsonConverter.ConvertNextDocument(parser, writer, yamlOptions, cancellationToken));
                }

                if (!hasDocument)
                {
                    break;
                }

                results.Add(JsonSerializer.Deserialize(buffer.WrittenSpan, jsonTypeInfo));
            }
            finally
            {
                buffer.Dispose();
            }
        }

        return results;
    }

    [RequiresUnreferencedCode("JSON deserialization uses reflection and cannot be statically analyzed.")]
    [RequiresDynamicCode("JSON deserialization may require dynamic code.")]
    private static List<T?> DeserializeDocumentsCore<T>(TextReader reader, JsonSerializerOptions? jsonOptions, YamlSerializerOptions? yamlOptions, CancellationToken cancellationToken)
    {
        var results = new List<T?>();
        var parser = TranslateYamlExceptions(() => CreateParser(reader, yamlOptions));

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var buffer = new PooledBufferWriter();

            try
            {
                bool hasDocument;
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    hasDocument = TranslateYamlExceptions(() =>
                        YamlToJsonConverter.ConvertNextDocument(parser, writer, yamlOptions, cancellationToken));
                }

                if (!hasDocument)
                {
                    break;
                }

                results.Add(JsonSerializer.Deserialize<T>(buffer.WrittenSpan, jsonOptions));
            }
            finally
            {
                buffer.Dispose();
            }
        }

        return results;
    }

    #endregion

    private static T TranslateYamlExceptions<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (YamlSerializationException)
        {
            throw;
        }
        catch (YamlException exception)
        {
            throw YamlExceptionTranslator.Translate(exception);
        }
    }

    private static void TranslateYamlExceptions(Action action)
    {
        TranslateYamlExceptions(() =>
        {
            action();
            return 0;
        });
    }

    private static StreamReader CreateStrictUtf8StreamReader(Stream stream)
    {
        Span<byte> prefix = stackalloc byte[3];
        var bytesRead = 0;

        while (bytesRead < prefix.Length)
        {
            var read = stream.Read(prefix[bytesRead..]);
            if (read == 0) break;
            bytesRead += read;
        }

        var hasBom = bytesRead == 3
            && prefix[0] == 0xEF
            && prefix[1] == 0xBB
            && prefix[2] == 0xBF;
        var replay = hasBom ? [] : prefix[..bytesRead].ToArray();
        var prefixedStream = new PrefixStream(stream, replay);

        return new StreamReader(
            prefixedStream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: true);
    }

    private static IParser CreateParser(string yaml, YamlSerializerOptions? yamlOptions)
    {
        return CreateParser(new StringReader(yaml), yamlOptions);
    }

    private static IParser CreateParser(TextReader reader, YamlSerializerOptions? yamlOptions)
    {
        var parser = new Parser(reader);

        return new AliasExpandingParser(parser, 1_000_000);
    }
}
