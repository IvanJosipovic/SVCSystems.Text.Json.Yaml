using System.Text.Json;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using Scalar = YamlDotNet.Core.Events.Scalar;

// Portions of this file are adapted from YamlDotNet.System.Text.Json
// (https://github.com/IvanJosipovic/YamlDotNet.System.Text.Json), MIT licensed.

namespace SVCSystems.Text.Json.Yaml.Internal;

/// <summary>Converts YAML parsing events into JSON tokens.</summary>
internal static class YamlToJsonConverter
{
    private const string TagPrefix = "tag:yaml.org,2002:";
    private const string StrTag = TagPrefix + "str";
    private const string NullTag = TagPrefix + "null";
    private const string BoolTag = TagPrefix + "bool";
    private const string IntTag = TagPrefix + "int";
    private const string FloatTag = TagPrefix + "float";
    private const string SeqTag = TagPrefix + "seq";
    private const string MapTag = TagPrefix + "map";
    private const string BinaryTag = TagPrefix + "binary";
    private const string TimestampTag = TagPrefix + "timestamp";

    private readonly record struct KeyIdentity(string Tag, string CanonicalValue);

    private sealed class MappingKeys
    {
        public HashSet<KeyIdentity> Values { get; } = [];
        public HashSet<string> JsonNames { get; } = new(StringComparer.Ordinal);
    }

    private sealed class Context(YamlSerializerOptions? options, CancellationToken cancellationToken)
    {
        internal const int MaxMergeDepth = 64;
        public CancellationToken CancellationToken { get; } = cancellationToken;
        public bool CanBeCanceled { get; } = cancellationToken.CanBeCanceled;
        public YamlScalarSchema ScalarSchema { get; } = options?.ScalarSchema ?? YamlScalarSchema.Core;
        public YamlCompatibility Compatibility { get; } = options?.Compatibility ?? YamlCompatibility.Yaml12;
        public YamlDuplicateKeyHandling DuplicateKeyHandling { get; } = options?.DuplicateKeyHandling ?? YamlDuplicateKeyHandling.Reject;
        public bool ResolveMergeKeys => Compatibility == YamlCompatibility.Kubernetes;
        public int MergeDepth { get; private set; }
        public MappingKeys PushMapping() => new();
        public void EnterMerge(ParsingEvent evt)
        {
            if (MergeDepth >= MaxMergeDepth)
            {
                throw new YamlException(evt.Start, evt.End,
                    $"The YAML input exceeds the maximum merge expansion depth of {MaxMergeDepth}.");
            }
            MergeDepth++;
        }
        public void ExitMerge() => MergeDepth--;
    }

    private abstract class EventSource
    {
        public abstract ParsingEvent? Read();
    }

    private sealed class LiveEventSource(IParser parser) : EventSource
    {
        public override ParsingEvent? Read()
        {
            ParsingEvent? evt;
            if (parser.Current is { } current)
            {
                evt = current;
            }
            else
            {
                if (!parser.MoveNext()) return null;
                evt = parser.Current!;
            }

            parser.MoveNext();
            return evt;
        }
    }

    private sealed class BufferedEventSource(IReadOnlyList<ParsingEvent> events) : EventSource
    {
        private int _index;

        public override ParsingEvent? Read() => _index < events.Count ? events[_index++] : null;
    }

    private sealed record MappingEntry(
        Scalar Key,
        List<ParsingEvent> ValueEvents,
        int Order,
        KeyIdentity? Identity,
        string? PropertyName,
        bool IsMergeKey);

    public static void Convert(IParser parser, Utf8JsonWriter writer, YamlSerializerOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (!ConvertNextDocument(parser, writer, options, cancellationToken))
        {
            throw new YamlException("The YAML input does not contain a document.");
        }

        if (parser.Current is DocumentStart)
        {
            throw new YamlException("Multiple YAML documents are not supported. Provide a single document per call.");
        }
    }

    public static bool ConvertNextDocument(IParser parser, Utf8JsonWriter writer, YamlSerializerOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (parser.Current is null && !parser.MoveNext()) return false;
        parser.TryConsume<StreamStart>(out _);

        if (!parser.TryConsume<DocumentStart>(out var documentStart)) return false;
        var context = new Context(options, cancellationToken);
        ValidateVersion(documentStart!, context.Compatibility);
        if (parser.TryConsume<DocumentEnd>(out _))
        {
            writer.WriteNullValue();
        }
        else if (parser.Current is Scalar
                 {
                     Value.Length: 0,
                     Style: ScalarStyle.Plain,
                     IsPlainImplicit: true,
                 })
        {
            writer.WriteNullValue();
            parser.MoveNext();
            ConsumeDocumentEnd(parser);
        }
        else
        {
            ConvertNode(new LiveEventSource(parser), writer, context);
            ConsumeDocumentEnd(parser);
        }

        parser.TryConsume<StreamEnd>(out _);
        return true;
    }

    private static void ValidateVersion(DocumentStart documentStart, YamlCompatibility compatibility)
    {
        if (documentStart.Version is not { } directive)
        {
            return;
        }

        var supported = directive.Version.Major == 1
            && (directive.Version.Minor == 2 ||
                directive.Version.Minor == 1 && compatibility == YamlCompatibility.Kubernetes);
        if (supported)
        {
            return;
        }

        throw new YamlException(documentStart.Start, documentStart.End,
            $"YAML version {directive.Version.Major}.{directive.Version.Minor} is not supported by the selected compatibility profile.");
    }

    private static void ConsumeDocumentEnd(IParser parser)
    {
        if (!parser.TryConsume<DocumentEnd>(out _))
        {
            throw new YamlException("The YAML input is not valid. A document end was expected.");
        }
    }

    private static YamlException UnexpectedEnd() => new("The YAML input ended in the middle of a node.");

    private static void ConvertNode(EventSource source, Utf8JsonWriter writer, Context context)
    {
        ConvertEvent(source.Read() ?? throw UnexpectedEnd(), source, writer, context);
    }

    private static void ConvertEvent(ParsingEvent evt, EventSource source, Utf8JsonWriter writer, Context context)
    {
        if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
        switch (evt)
        {
            case Scalar scalar:
                WriteScalar(scalar, writer, context);
                return;

            case SequenceStart sequence:
                ValidateCollectionTag(sequence.Tag, SeqTag, sequence, "sequence");
                writer.WriteStartArray();
                while (true)
                {
                    if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
                    var next = source.Read() ?? throw UnexpectedEnd();
                    if (next is SequenceEnd) break;
                    ConvertEvent(next, source, writer, context);
                }
                writer.WriteEndArray();
                return;

            case MappingStart mapping:
                ValidateCollectionTag(mapping.Tag, MapTag, mapping, "mapping");
                ConvertMapping(source, writer, context, evt);
                return;

            case AnchorAlias alias:
                throw UndefinedAlias(alias);

            default:
                throw new YamlException("The YAML input contains an event that is not supported.");
        }
    }

    private static void ConvertMapping(EventSource source, Utf8JsonWriter writer, Context context, ParsingEvent evt)
    {
        writer.WriteStartObject();
        var keys = context.PushMapping();

        if (!context.ResolveMergeKeys && context.DuplicateKeyHandling == YamlDuplicateKeyHandling.Reject)
        {
            ConvertMappingStreaming(source, writer, context, keys);
            writer.WriteEndObject();
            return;
        }

        List<MappingEntry> entries = [];

        while (true)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            var keyEvt = source.Read() ?? throw UnexpectedEnd();
            if (keyEvt is MappingEnd) break;

            if (keyEvt is not Scalar key)
            {
                throw keyEvt switch
                {
                    AnchorAlias alias => UndefinedAlias(alias),
                    SequenceStart sequenceKey => new YamlException(sequenceKey.Start, sequenceKey.End,
                        "Complex mapping keys (sequences or mappings used as keys) are not supported because JSON requires string keys."),
                    MappingStart mappingKey => new YamlException(mappingKey.Start, mappingKey.End,
                        "Complex mapping keys (sequences or mappings used as keys) are not supported because JSON requires string keys."),
                    _ => new YamlException("The YAML input contains an event that is not supported as a mapping key."),
                };
            }

            entries.Add(CreateMappingEntry(key, ReadNodeEvents(source, context.CancellationToken), entries.Count, context));
        }

        foreach (var entry in ExpandMergeEntries(entries, context))
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            var key = entry.Key;
            var identity = entry.Identity!.Value;
            var propertyName = entry.PropertyName!;
            if (!keys.Values.Add(identity))
            {
                throw new YamlException(key.Start, key.End,
                    $"The YAML input contains the duplicate mapping key '{key.Value}'. YAML mapping keys must be unique.");
            }

            if (!keys.JsonNames.Add(propertyName))
            {
                throw new YamlException(key.Start, key.End,
                    $"The scalar mapping key '{key.Value}' collides with another key when projected to the JSON property name '{propertyName}'.");
            }

            writer.WritePropertyName(propertyName);
            ConvertNode(new BufferedEventSource(entry.ValueEvents), writer, context);
        }

        writer.WriteEndObject();
    }

    private static void ConvertMappingStreaming(EventSource source, Utf8JsonWriter writer, Context context, MappingKeys keys)
    {
        while (true)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            var keyEvt = source.Read() ?? throw UnexpectedEnd();
            if (keyEvt is MappingEnd)
            {
                return;
            }

            if (keyEvt is not Scalar key)
            {
                throw keyEvt switch
                {
                    AnchorAlias alias => UndefinedAlias(alias),
                    SequenceStart sequenceKey => new YamlException(sequenceKey.Start, sequenceKey.End,
                        "Complex mapping keys (sequences or mappings used as keys) are not supported because JSON requires string keys."),
                    MappingStart mappingKey => new YamlException(mappingKey.Start, mappingKey.End,
                        "Complex mapping keys (sequences or mappings used as keys) are not supported because JSON requires string keys."),
                    _ => new YamlException("The YAML input contains an event that is not supported as a mapping key."),
                };
            }

            var (identity, propertyName) = ResolveMappingKey(key, context);
            if (!keys.Values.Add(identity))
            {
                throw new YamlException(key.Start, key.End,
                    $"The YAML input contains the duplicate mapping key '{key.Value}'. YAML mapping keys must be unique.");
            }

            if (!keys.JsonNames.Add(propertyName))
            {
                throw new YamlException(key.Start, key.End,
                    $"The scalar mapping key '{key.Value}' collides with another key when projected to the JSON property name '{propertyName}'.");
            }

            writer.WritePropertyName(propertyName);
            ConvertNode(source, writer, context);
        }
    }

    private static MappingEntry CreateMappingEntry(
        Scalar key,
        List<ParsingEvent> valueEvents,
        int order,
        Context context)
    {
        var isMergeKey = IsMergeKey(key);
        if (isMergeKey && context.ResolveMergeKeys)
        {
            return new MappingEntry(key, valueEvents, order, null, null, true);
        }

        var (identity, propertyName) = ResolveMappingKey(key, context);
        return new MappingEntry(key, valueEvents, order, identity, propertyName, false);
    }

    private static List<MappingEntry> ExpandMergeEntries(List<MappingEntry> entries, Context context)
    {
        if (!context.ResolveMergeKeys)
        {
            if (context.DuplicateKeyHandling == YamlDuplicateKeyHandling.LastWins)
            {
                return SelectLastDuplicateEntries(entries, context, ValidateDiscardedValue);
            }

            return entries;
        }

        ValidateUniqueEntries(entries, context);

        HashSet<KeyIdentity> explicitIdentities = [];
        for (var index = 0; index < entries.Count; index++)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            var entry = entries[index];
            if (!entry.IsMergeKey)
            {
                explicitIdentities.Add(entry.Identity!.Value);
            }
        }

        Dictionary<string, int> lastExplicitEntryByName = new(StringComparer.Ordinal);
        if (context.DuplicateKeyHandling == YamlDuplicateKeyHandling.LastWins)
        {
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                if (!entry.IsMergeKey)
                {
                    lastExplicitEntryByName[entry.PropertyName!] = index;
                }
            }
        }

        List<MappingEntry> result = [];
        HashSet<KeyIdentity> mergedIdentities = [];
        var lastMergeDirective = -1;
        if (context.DuplicateKeyHandling == YamlDuplicateKeyHandling.LastWins)
        {
            for (var index = 0; index < entries.Count; index++)
            {
                if (entries[index].IsMergeKey) lastMergeDirective = index;
            }
        }

        foreach (var entry in entries)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            if (!entry.IsMergeKey)
            {
                var name = entry.PropertyName!;
                if (context.DuplicateKeyHandling != YamlDuplicateKeyHandling.LastWins
                    || lastExplicitEntryByName[name] == entry.Order)
                {
                    result.Add(entry);
                }
                else
                {
                    ValidateDiscardedValue(entry, context);
                }

                continue;
            }

            if (context.DuplicateKeyHandling == YamlDuplicateKeyHandling.LastWins
                && entry.Order != lastMergeDirective)
            {
                continue;
            }

            foreach (var mergedEntry in ReadMergeEntries(entry, context))
            {
                if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
                var identity = mergedEntry.Identity!.Value;
                if (explicitIdentities.Contains(identity) || !mergedIdentities.Add(identity))
                {
                    ValidateDiscardedValue(mergedEntry, context);
                    continue;
                }

                result.Add(mergedEntry with { Order = entry.Order });
            }
        }

        if (context.DuplicateKeyHandling == YamlDuplicateKeyHandling.LastWins)
        {
            result = SelectLastDuplicateEntries(result, context, ValidateDiscardedValue);
        }

        return result;
    }

    private static List<MappingEntry> SelectLastDuplicateEntries(
        List<MappingEntry> entries,
        Context context,
        Action<MappingEntry, Context>? validateDiscarded = null)
    {
        Dictionary<string, int> lastIndexByName = new(StringComparer.Ordinal);
        for (var index = 0; index < entries.Count; index++)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            lastIndexByName[entries[index].PropertyName!] = index;
        }

        List<MappingEntry> result = [];
        for (var index = 0; index < entries.Count; index++)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            var entry = entries[index];
            if (lastIndexByName[entry.PropertyName!] == index)
            {
                result.Add(entry);
            }
            else
            {
                validateDiscarded?.Invoke(entry, context);
            }
        }

        return result;
    }

    private static IEnumerable<MappingEntry> ReadMergeEntries(MappingEntry mergeEntry, Context context)
    {
        if (mergeEntry.ValueEvents.Count == 0)
        {
            throw UnrecognizedMergeKey(mergeEntry.Key);
        }

        var first = mergeEntry.ValueEvents[0];
        if (first is MappingStart)
        {
            return ExpandMergeSource(mergeEntry.ValueEvents, context);
        }

        if (first is SequenceStart sequence)
        {
            List<MappingEntry> merged = [];
            ValidateCollectionTag(sequence.Tag, SeqTag, sequence, "sequence");
            var index = 1;
            while (index < mergeEntry.ValueEvents.Count && mergeEntry.ValueEvents[index] is not SequenceEnd)
            {
                var start = index;
                var value = ReadNodeEvents(mergeEntry.ValueEvents, ref index, context.CancellationToken);
                if (value[0] is not MappingStart mapping)
                {
                    throw UnrecognizedMergeKey(mergeEntry.Key);
                }

                ValidateCollectionTag(mapping.Tag, MapTag, mapping, "mapping");
                merged.AddRange(ExpandMergeSource(value, context));
                if (index <= start)
                {
                    throw UnrecognizedMergeKey(mergeEntry.Key);
                }
            }

            return merged;
        }

        throw UnrecognizedMergeKey(mergeEntry.Key);
    }

    private static List<MappingEntry> ExpandMergeSource(List<ParsingEvent> mappingEvents, Context context)
    {
        var mapping = (MappingStart)mappingEvents[0];
        ValidateCollectionTag(mapping.Tag, MapTag, mapping, "mapping");
        context.EnterMerge(mapping);
        try
        {
            var sourceEntries = ReadMappingEntries(mappingEvents, context);
            return ExpandMergeEntries(sourceEntries, context);
        }
        finally
        {
            context.ExitMerge();
        }
    }

    private static void ValidateDiscardedValue(MappingEntry entry, Context context)
    {
        using Utf8JsonWriter writer = new(Stream.Null);
        ConvertNode(new BufferedEventSource(entry.ValueEvents), writer, context);
        writer.Flush();
    }

    private static void ValidateUniqueEntries(List<MappingEntry> entries, Context context)
    {
        if (context.DuplicateKeyHandling != YamlDuplicateKeyHandling.Reject)
        {
            return;
        }

        HashSet<KeyIdentity> identities = [];
        HashSet<string> names = new(StringComparer.Ordinal);
        var sawMergeKey = false;
        foreach (var entry in entries)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            if (entry.IsMergeKey)
            {
                if (sawMergeKey)
                {
                    throw new YamlException(entry.Key.Start, entry.Key.End,
                        "The YAML input contains the duplicate mapping key '<<'. YAML mapping keys must be unique.");
                }

                sawMergeKey = true;
                continue;
            }

            var identity = entry.Identity!.Value;
            var name = entry.PropertyName!;
            if (!identities.Add(identity))
            {
                throw new YamlException(entry.Key.Start, entry.Key.End,
                    $"The YAML input contains the duplicate mapping key '{entry.Key.Value}'. YAML mapping keys must be unique.");
            }

            if (!names.Add(name))
            {
                throw new YamlException(entry.Key.Start, entry.Key.End,
                    $"The scalar mapping key '{entry.Key.Value}' collides with another key when projected to the JSON property name '{name}'.");
            }
        }
    }

    private static List<MappingEntry> ReadMappingEntries(IReadOnlyList<ParsingEvent> events, Context context)
    {
        List<MappingEntry> entries = [];
        var index = 1;
        while (index < events.Count && events[index] is not MappingEnd)
        {
            if (context.CanBeCanceled) context.CancellationToken.ThrowIfCancellationRequested();
            if (events[index++] is not Scalar key)
            {
                throw new YamlException("Complex mapping keys (sequences or mappings used as keys) are not supported because JSON requires string keys.");
            }

            var valueEvents = ReadNodeEvents(events, ref index, context.CancellationToken);
            entries.Add(CreateMappingEntry(key, valueEvents, entries.Count, context));
        }

        if (index >= events.Count || events[index] is not MappingEnd)
        {
            throw UnexpectedEnd();
        }

        return entries;
    }

    private static List<ParsingEvent> ReadNodeEvents(EventSource source, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var first = source.Read() ?? throw UnexpectedEnd();
        List<ParsingEvent> events = [first];
        var nesting = first.NestingIncrease;
        while (nesting > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = source.Read() ?? throw UnexpectedEnd();
            events.Add(next);
            nesting += next.NestingIncrease;
        }

        return events;
    }

    private static List<ParsingEvent> ReadNodeEvents(IReadOnlyList<ParsingEvent> source, ref int index, CancellationToken cancellationToken = default)
    {
        if (index >= source.Count)
        {
            throw UnexpectedEnd();
        }

        var first = source[index++];
        List<ParsingEvent> events = [first];
        var nesting = first.NestingIncrease;
        while (nesting > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index >= source.Count)
            {
                throw UnexpectedEnd();
            }

            var next = source[index++];
            events.Add(next);
            nesting += next.NestingIncrease;
        }

        return events;
    }

    private static bool IsMergeKey(Scalar scalar)
    {
        const string mergeTag = "tag:yaml.org,2002:merge";
        return scalar.Value == "<<"
            && scalar.Style == ScalarStyle.Plain
            && scalar.Tag != "!"
            && (!IsTagged(scalar.Tag) || GetTag(scalar.Tag) == mergeTag);
    }

    private static YamlException UnrecognizedMergeKey(Scalar key) =>
        new(key.Start, key.End, "Unrecognized merge key pattern");

    private static (KeyIdentity Identity, string PropertyName) ResolveMappingKey(Scalar scalar, Context context)
    {
        var tag = GetTag(scalar.Tag);
        var kind = ResolveScalarKind(scalar, context);
        string canonical;
        string propertyName;

        switch (kind)
        {
            case JsonScalarKind.String:
                canonical = propertyName = scalar.Value;
                tag = StrTag;
                break;
            case JsonScalarKind.BinaryString:
                canonical = propertyName = DecodeBinaryScalar(scalar);
                tag = StrTag;
                break;
            case JsonScalarKind.Null:
                canonical = propertyName = "null";
                tag = NullTag;
                break;
            case JsonScalarKind.Boolean:
                JsonScalarResolver.TryResolveTaggedBoolean(scalar.Value, context.ScalarSchema, context.Compatibility, out var booleanValue);
                canonical = propertyName = booleanValue ? "true" : "false";
                tag = BoolTag;
                break;
            case JsonScalarKind.Integer:
                canonical = propertyName = JsonScalarResolver.NormalizeInteger(scalar.Value, context.Compatibility);
                tag = IntTag;
                break;
            case JsonScalarKind.Float:
                if (JsonScalarResolver.IsSpecialFloat(scalar.Value))
                {
                    throw UnsupportedSpecialFloat(scalar);
                }
                canonical = JsonScalarResolver.CanonicalFloat(scalar.Value);
                propertyName = double.Parse(
                    JsonScalarResolver.NormalizeFloat(scalar.Value),
                    System.Globalization.CultureInfo.InvariantCulture)
                    .ToString("G17", System.Globalization.CultureInfo.InvariantCulture);
                tag = FloatTag;
                break;
            default:
                throw new InvalidOperationException("Unknown YAML scalar kind.");
        }

        return (new KeyIdentity(tag, canonical), propertyName);
    }

    private static void WriteScalar(Scalar scalar, Utf8JsonWriter writer, Context context)
    {
        var kind = ResolveScalarKind(scalar, context);

        switch (kind)
        {
            case JsonScalarKind.String:
                writer.WriteStringValue(scalar.Value);
                return;
            case JsonScalarKind.BinaryString:
                writer.WriteStringValue(DecodeBinaryScalar(scalar));
                return;
            case JsonScalarKind.Null:
                writer.WriteNullValue();
                return;
            case JsonScalarKind.Boolean:
                JsonScalarResolver.TryResolveTaggedBoolean(scalar.Value, context.ScalarSchema, context.Compatibility, out var value);
                writer.WriteBooleanValue(value);
                return;
            case JsonScalarKind.Integer:
                var normalized = JsonScalarResolver.NormalizeInteger(scalar.Value, context.Compatibility);
                var jsonInteger = scalar.Value.StartsWith('-') && normalized == "0" ? "-0" : normalized;
                writer.WriteRawValue(jsonInteger, skipInputValidation: false);
                return;
            case JsonScalarKind.Float:
                if (JsonScalarResolver.IsSpecialFloat(scalar.Value)) throw UnsupportedSpecialFloat(scalar);
                writer.WriteRawValue(JsonScalarResolver.NormalizeFloat(scalar.Value), skipInputValidation: false);
                return;
            default:
                throw new InvalidOperationException("Unknown YAML scalar kind.");
        }
    }

    private static string DecodeBinaryScalar(Scalar scalar)
    {
        try
        {
            var bytes = System.Convert.FromBase64String(scalar.Value);
            return System.Text.Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            throw new YamlException(scalar.Start, scalar.End, "The !!binary scalar contains invalid base64 data.");
        }
    }

    private static JsonScalarKind ResolveScalarKind(Scalar scalar, Context context)
    {
        // The explicit non-specific tag "!" resolves scalar nodes to strings by YAML convention.
        if (scalar.Tag == "!") return JsonScalarKind.String;

        var tag = GetTag(scalar.Tag);
        if (tag.Length == 0)
        {
            var implicitKind = JsonScalarResolver.ResolveImplicit(scalar, context.ScalarSchema, context.Compatibility);
            if (implicitKind == JsonScalarKind.Error)
            {
                throw UnresolvedJsonSchemaScalar(scalar);
            }

            if (implicitKind == JsonScalarKind.Float && JsonScalarResolver.IsSpecialFloat(scalar.Value))
            {
                throw UnsupportedSpecialFloat(scalar);
            }
            return implicitKind;
        }

        switch (tag)
        {
            case StrTag:
                return JsonScalarKind.String;
            case BinaryTag when context.Compatibility == YamlCompatibility.Kubernetes:
                return JsonScalarKind.BinaryString;
            case TimestampTag when context.Compatibility == YamlCompatibility.Kubernetes:
                return JsonScalarKind.String;
            case NullTag:
                if (JsonScalarResolver.IsNullScalar(scalar.Value, context.ScalarSchema)) return JsonScalarKind.Null;
                break;
            case BoolTag:
                if (JsonScalarResolver.TryResolveTaggedBoolean(scalar.Value, context.ScalarSchema, context.Compatibility, out _)) return JsonScalarKind.Boolean;
                break;
            case IntTag:
                if (JsonScalarResolver.IsIntegerScalar(scalar.Value, context.ScalarSchema, context.Compatibility)) return JsonScalarKind.Integer;
                break;
            case FloatTag:
                if (JsonScalarResolver.IsSpecialFloat(scalar.Value)) throw UnsupportedSpecialFloat(scalar);
                if (JsonScalarResolver.IsFloatScalar(scalar.Value, context.ScalarSchema)
                    || IsDecimalInteger(scalar.Value, context.ScalarSchema)) return JsonScalarKind.Float;
                break;
            default:
                throw new YamlException(scalar.Start, scalar.End,
                    $"The YAML tag '{tag}' is not supported. Supported tags are !!str, !!null, !!bool, !!int, !!float, !!seq, and !!map.");
        }

        throw new YamlException(scalar.Start, scalar.End,
            $"The value '{scalar.Value}' cannot be resolved using the YAML tag '{tag}'.");
    }

    private static YamlException UnresolvedJsonSchemaScalar(Scalar scalar)
    {
        return new YamlException(scalar.Start, scalar.End,
            $"The plain scalar '{scalar.Value}' does not match the YAML 1.2 JSON schema. Quote it or tag it with !!str to represent a string.");
    }

    private static bool IsDecimalInteger(string value, YamlScalarSchema schema)
    {
        if (schema == YamlScalarSchema.Json)
        {
            return JsonScalarResolver.IsIntegerScalar(value, schema);
        }

        return value.Length > 0
            && JsonScalarResolver.IsIntegerScalar(value, YamlScalarSchema.Core)
            && !value.AsSpan(value[0] is '-' or '+' ? 1 : 0).StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && !value.AsSpan(value[0] is '-' or '+' ? 1 : 0).StartsWith("0o", StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateCollectionTag(TagName tagName, string expectedTag, ParsingEvent evt, string kind)
    {
        var tag = GetTag(tagName);
        if (tag.Length != 0 && tag != expectedTag)
        {
            throw new YamlException(evt.Start, evt.End,
                $"The YAML tag '{tag}' is not supported on a {kind} node. Expected '!!{(kind == "sequence" ? "seq" : "map")}' or no specific tag.");
        }
    }

    private static YamlException UnsupportedSpecialFloat(Scalar scalar)
    {
        return new YamlException(scalar.Start, scalar.End,
            $"The scalar '{scalar.Value}' is not supported because it has no JSON number representation. Quote the value ('\"{scalar.Value}\"') to treat it as a string.");
    }

    private static YamlException UndefinedAlias(AnchorAlias alias)
    {
        return new YamlException(alias.Start, alias.End,
            $"The alias '{alias.Value}' refers to an anchor that is not defined earlier in the document. Anchors must be defined before they are aliased.");
    }

    private static bool IsTagged(TagName tag) => !tag.IsEmpty && !tag.IsNonSpecific;
    private static string GetTag(TagName tag) => IsTagged(tag) ? tag.Value : "";
}
