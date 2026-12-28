using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SVCSystems.Text.Json.Yaml;
using SVCSystems.Text.Json.Yaml.Internal;
using YamlDotNet.Core;

namespace SVCSystems.Text.Json.Yaml.Tests;

/// <summary>
/// Unit tests for the internal YAML to JSON token converter (plan phase 3): edge case scalar
/// resolution, tags, duplicate keys and unsupported constructs.
/// </summary>
public partial class YamlToJsonConverterTests
{
    [Theory]
    [InlineData("value: true", "true")]
    [InlineData("value: True", "true")]
    [InlineData("value: false", "false")]
    [InlineData("value: 42", "42")]
    [InlineData("value: -42", "-42")]
    [InlineData("value: +42", "42")]
    [InlineData("value: 007", "7")]
    [InlineData("value: 1.25", "1.25")]
    [InlineData("value: 1.20", "1.20")]
    [InlineData("value: 1e5", "1e5")]
    [InlineData("value: \"1.20\"", "\"1.20\"")]
    [InlineData("value: '1.20'", "\"1.20\"")]
    [InlineData("value: null", "null")]
    [InlineData("value: ~", "null")]
    [InlineData("value:", "null")]
    [InlineData("value: \"null\"", "\"null\"")]
    [InlineData("value: y", "\"y\"")]
    [InlineData("value: 2026-01-01", "\"2026-01-01\"")]
    [InlineData("value: !!str 123", "\"123\"")]
    [InlineData("value: !!int 3", "3")]
    [InlineData("value: !!bool true", "true")]
    [InlineData("value: 99999999999999999999", "99999999999999999999")]
    public void ResolvesScalarsPerTheJsonSchema(string yaml, string expectedJson)
    {
        var json = ConvertToJson(yaml);

        json.ShouldBe($"{{\"value\":{expectedJson}}}");
    }

    [Theory]
    [InlineData("value: 1,000", "\"1,000\"")]
    [InlineData("value: 1..2", "\"1..2\"")]
    [InlineData("value: 2026-01-01T00:00:00Z", "\"2026-01-01T00:00:00Z\"")]
    public void ResolvesNonNumericScalarsAsStrings(string yaml, string expectedJson)
    {
        ConvertToJson(yaml).ShouldBe($"{{\"value\":{expectedJson}}}");
    }

    [Theory]
    [InlineData("value: .inf")]
    [InlineData("value: -.inf")]
    [InlineData("value: .nan")]
    public void RejectsScalarsWithoutJsonRepresentation(string yaml)
    {
        Should.Throw<YamlException>(() => ConvertToJson(yaml));
    }

    [Theory]
    [InlineData("value: !!binary aGk=")]
    [InlineData("value: !Custom 123")]
    [InlineData("value: !!timestamp 2026-01-01T00:00:00Z")]
    [InlineData("value: !!int \"1.5\"")]
    [InlineData("value: !!bool \"yes\"")]
    public void RejectsUnsupportedTags(string yaml)
    {
        Should.Throw<YamlException>(() => ConvertToJson(yaml));
    }

    [Fact]
    public void RejectsDuplicateKeysByDefault()
    {
        var exception = Should.Throw<YamlException>(() => ConvertToJson("""
            a: 1
            b: 2
            a: 3
            """));

        exception.Message.ShouldContain("duplicate mapping key 'a'");
    }

    [Fact]
    public void TracksDuplicateKeysPerMappingLevel()
    {
        // The same key in sibling mappings is not a duplicate.
        var json = ConvertToJson("""
            items:
            - name: a
              value: 1
            - name: b
              value: 2
            """);

        json.ShouldContain("\"name\":\"a\"");
        json.ShouldContain("\"name\":\"b\"");
    }

    [Fact]
    public void ScalarMappingKeysAreWrittenAsJsonStringKeys()
    {
        // Supported scalar keys are projected to canonical JSON property names.
        ConvertToJson("1: a").ShouldBe("{\"1\":\"a\"}");
        ConvertToJson("true: a").ShouldBe("{\"true\":\"a\"}");
        ConvertToJson("01: a").ShouldBe("{\"1\":\"a\"}");

        // Complex keys (sequences or mappings used as keys) are rejected.
        Should.Throw<YamlException>(() => ConvertToJson("? [1, 2]\n: value")).Message.ShouldContain("Complex mapping keys");
    }

    [Theory]
    [InlineData("1: a\n01: b")]
    [InlineData("true: a\nTrue: b")]
    [InlineData("1.0: a\n1e0: b")]
    public void RejectsDuplicateKeysByYamlTagAndCanonicalValue(string yaml)
    {
        Should.Throw<YamlException>(() => ConvertToJson(yaml)).Message.ShouldContain("duplicate mapping key");
    }

    [Fact]
    public void RejectsDifferentYamlKeysThatCollideAsJsonNames()
    {
        Should.Throw<YamlException>(() => ConvertToJson("true: boolean\n\"true\": string"))
            .Message.ShouldContain("collides with another key");
        Should.Throw<YamlException>(() => ConvertToJson("1: integer\n\"1\": string"))
            .Message.ShouldContain("collides with another key");
    }

    [Fact]
    public void RejectsMultipleDocuments()
    {
        Should.Throw<YamlException>(() => ConvertToJson("""
            a: 1
            ---
            a: 2
            """)).Message.ShouldContain("Multiple YAML documents");
    }

    [Fact]
    public void ExpandsAnchorsAndAliases()
    {
        var json = ConvertToJson("""
            base: &anchor
              x: 1
            copy: *anchor
            """);

        json.ShouldContain("\"base\":{\"x\":1}");
        json.ShouldContain("\"copy\":{\"x\":1}");
    }

    [Fact]
    public void KubernetesCompatibilityResolvesLegacyScalars()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        var json = ConvertToJson("""
            yesValue: yes
            offValue: off
            octal: 0777
            ordinary: 08
            """, options);

        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("yesValue").GetBoolean().ShouldBeTrue();
        document.RootElement.GetProperty("offValue").GetBoolean().ShouldBeFalse();
        document.RootElement.GetProperty("octal").GetInt32().ShouldBe(511);
        document.RootElement.GetProperty("ordinary").GetInt32().ShouldBe(8);

        using var yaml12 = JsonDocument.Parse(ConvertToJson("""
            yesValue: yes
            octal: 0777
            """));
        yaml12.RootElement.GetProperty("yesValue").GetString().ShouldBe("yes");
        yaml12.RootElement.GetProperty("octal").GetInt32().ShouldBe(777);
    }

    [Fact]
    public void KubernetesCompatibilityDoesNotOverrideJsonScalarSchema()
    {
        var options = new YamlSerializerOptions
        {
            Compatibility = YamlCompatibility.Kubernetes,
            ScalarSchema = YamlScalarSchema.Json,
        };

        ConvertToJson("'yesValue': 'yes'\n'octal': '0777'", options)
            .ShouldBe("{\"yesValue\":\"yes\",\"octal\":\"0777\"}");
        Should.Throw<YamlException>(() => ConvertToJson("'yesValue': yes", options));
    }

    [Fact]
    public void ResolvesMergeKeysWithYamlPrecedenceInKubernetesMode()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        var json = ConvertToJson("""
            first: &first
              winner: first
              fromFirst: true
            second: &second
              winner: second
              fromSecond: true
            target:
              winner: explicit
              <<: [*first, *second]
            """, options);

        using var document = JsonDocument.Parse(json);
        var target = document.RootElement.GetProperty("target");
        target.GetProperty("winner").GetString().ShouldBe("explicit");
        target.GetProperty("fromFirst").GetBoolean().ShouldBeTrue();
        target.GetProperty("fromSecond").GetBoolean().ShouldBeTrue();

        var firstWins = ConvertToJson("""
            first: &first {winner: first}
            second: &second {winner: second}
            target: {<<: [*first, *second]}
            """, options);
        using var firstWinsDocument = JsonDocument.Parse(firstWins);
        firstWinsDocument.RootElement.GetProperty("target").GetProperty("winner").GetString().ShouldBe("first");
    }

    [Fact]
    public void RejectsDuplicateKeysInsideMergedMappings()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        var exception = Should.Throw<YamlException>(() => ConvertToJson("""
            target:
              value: explicit
              <<: {value: first, value: second}
            """, options));

        exception.Message.ShouldContain("duplicate mapping key 'value'");
    }

    [Fact]
    public void LastWinsUsesOnlyTheLastMergeDirective()
    {
        var options = new YamlSerializerOptions
        {
            Compatibility = YamlCompatibility.Kubernetes,
            DuplicateKeyHandling = YamlDuplicateKeyHandling.LastWins,
        };
        var json = ConvertToJson("""
            target:
              <<: {fromFirst: yes}
              <<: {fromLast: yes}
            """, options);

        using var document = JsonDocument.Parse(json);
        var target = document.RootElement.GetProperty("target");
        target.TryGetProperty("fromFirst", out _).ShouldBeFalse();
        target.GetProperty("fromLast").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public void MergePrecedenceUsesYamlKeyIdentityBeforeJsonNameCollisionChecks()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        Should.Throw<YamlException>(() => ConvertToJson("target: {<<: {true: bool, \"true\": string}}", options))
            .Message.ShouldContain("collides with another key");
    }

    [Fact]
    public void ValidatesValuesAndKeysDiscardedByMergePrecedence()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        Should.Throw<YamlException>(() => ConvertToJson("target: {value: explicit, <<: {value: !!binary bad}}", options))
            .Message.ShouldContain("invalid base64");
        Should.Throw<YamlException>(() => ConvertToJson("target: {value: first, !!binary bad: second}", new YamlSerializerOptions
        {
            Compatibility = YamlCompatibility.Kubernetes,
            DuplicateKeyHandling = YamlDuplicateKeyHandling.LastWins,
        })).Message.ShouldContain("invalid base64");
    }

    [Fact]
    public void RejectsIncompatibleTagsOnMergeCollections()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        Should.Throw<YamlException>(() => ConvertToJson("target: {<<: !!set {value: yes}}", options))
            .Message.ShouldContain("not supported on a mapping");
        Should.Throw<YamlException>(() => ConvertToJson("target: {<<: !!set [{value: yes}]}", options))
            .Message.ShouldContain("not supported on a sequence");
    }

    [Fact]
    public void ExplicitNonSpecificTagPreventsMergeKeyRecognition()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        using var document = JsonDocument.Parse(ConvertToJson("target: {! <<: literal}", options));
        document.RootElement.GetProperty("target").GetProperty("<<").GetString().ShouldBe("literal");
    }

    [Fact]
    public void QuotedAndExplicitStringMergeLookingKeysStayOrdinaryWhenMergeResolutionIsEnabled()
    {
        var options = new YamlSerializerOptions { Compatibility = YamlCompatibility.Kubernetes };
        var quotedJson = ConvertToJson("\"<<\": quoted", options);
        var taggedJson = ConvertToJson("!!str <<: tagged", options);

        using var quotedDocument = JsonDocument.Parse(quotedJson);
        using var taggedDocument = JsonDocument.Parse(taggedJson);
        quotedDocument.RootElement.GetProperty("<<").GetString().ShouldBe("quoted");
        taggedDocument.RootElement.GetProperty("<<").GetString().ShouldBe("tagged");
    }

    [Fact]
    public void LastWinsDuplicateModeKeepsTheLastProjectedKey()
    {
        var options = new YamlSerializerOptions { DuplicateKeyHandling = YamlDuplicateKeyHandling.LastWins };

        ConvertToJson("value: first\nvalue: second", options).ShouldBe("{\"value\":\"second\"}");
    }

    [Fact]
    public void ExpandsNestedAnchors()
    {
        var json = ConvertToJson("""
            outer: &outer
              inner: &inner
                x: 1
              alias: *inner
            replay: *outer
            """);

        json.ShouldContain("\"outer\":{\"inner\":{\"x\":1},\"alias\":{\"x\":1}}");
        json.ShouldContain("\"replay\":{\"inner\":{\"x\":1},\"alias\":{\"x\":1}}");
    }

    [Fact]
    public void ReplayedNestedAnchorDoesNotReplaceALaterSourceDeclaration()
    {
        var json = ConvertToJson("""
            root: &root
              nested: &value old
            latest: &value new
            copy: *root
            alias: *value
            """);

        json.ShouldContain("\"latest\":\"new\"");
        json.ShouldContain("\"copy\":{\"nested\":\"old\"}");
        json.ShouldContain("\"alias\":\"new\"");
    }

    [Fact]
    public void RejectsUndefinedAliases()
    {
        Should.Throw<YamlException>(() => ConvertToJson("copy: *missing"))
            .Message.ShouldContain("missing");
    }

    [Fact]
    public void RejectsCyclicAliasesAsUnrepresentableByJson()
    {
        Should.Throw<YamlException>(() => ConvertToJson("self: &node {next: *node}"))
            .Message.ShouldContain("cyclic YAML graph");
    }

    [Fact]
    public void ReusedAnchorNameBindsAliasesToItsMostRecentDefinition()
    {
        var json = ConvertToJson("""
            outer: &same
              first: one
              inner: &same
                value: two
              copy: *same
            after: *same
            """);

        json.ShouldContain("\"copy\":{\"value\":\"two\"}");
        json.ShouldContain("\"after\":{\"value\":\"two\"}");
    }

    [Fact]
    public void ExplicitScalarTagsApplyToQuotedValues()
    {
        ConvertToJson("value: !!int \"3\"").ShouldBe("{\"value\":3}");
        ConvertToJson("value: !!bool 'true'").ShouldBe("{\"value\":true}");
        ConvertToJson("value: !!null \"null\"").ShouldBe("{\"value\":null}");
    }

    [Fact]
    public void BoundsNestedAnchorBufferingInternally()
    {
        const int anchors = 10;
        var yaml = string.Join("\n", Enumerable.Range(0, anchors).Select(i =>
            new string(' ', i * 2) + $"a{i}: &a{i}"));

        var parser = new AliasExpandingParser(new Parser(new StringReader(yaml)), maxExpansionEvents: 20);
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);

        Should.Throw<YamlException>(() => YamlToJsonConverter.Convert(parser, writer))
            .Message.ShouldContain("alias buffer limit");
    }

    [Fact]
    public void BoundsAliasExpansionInternally()
    {
        var lines = new List<string> { "a: &a [0, 1]" };
        lines.AddRange(Enumerable.Range('b', 20).Select(i =>
            $"{(char)i}: &{(char)i} [*{(char)(i - 1)}, *{(char)(i - 1)}]"));
        lines.Add("result: [*u, *u]");
        var yaml = string.Join(Environment.NewLine, lines);

        Should.Throw<YamlException>(() => ConvertToJson(yaml))
            .Message.ShouldContain("alias expansion limit");
    }

    [Fact]
    public void RejectsNestingBeyondMaxDepth()
    {
        const int depth = 65;
        var yaml = string.Concat(Enumerable.Repeat("- ", depth)) + "1";

        Should.Throw<JsonException>(() => YamlSerializer.Deserialize(yaml, TestJsonContext.Default.JsonElement))
            .Message.ShouldContain("maximum configured depth");

    }

    [Fact]
    public void SiblingCollectionsDoNotAccumulateNestingDepth()
    {
        // Regression: mappings did not decrement the depth counter, so any document with more
        // than MaxDepth sibling collections (for example a large list of objects) was rejected.
        var builder = new System.Text.StringBuilder();
        for (var i = 0; i < 200; i++)
        {
            builder.Append("- id: ").Append(i).AppendLine();
            builder.AppendLine("  name: item");
        }

        var element = YamlSerializer.Deserialize(builder.ToString(), TestJsonContext.Default.JsonElement);

        element.GetArrayLength().ShouldBe(200);
        element[199].GetProperty("id").GetInt32().ShouldBe(199);
    }

    [Fact]
    public void SupportsBlockScalars()
    {
        var json = ConvertToJson("""
            text: |
              line one
              line two
            """);

        json.ShouldContain("\"text\":\"line one\\nline two\"");
    }

    [Fact]
    public void RejectsEmptyInput()
    {
        Should.Throw<YamlException>(() => ConvertToJson(""));
        Should.Throw<YamlException>(() => ConvertToJson("   \n"));
    }

    [Fact]
    public void HandlesEmptyDocumentsAsNull()
    {
        ConvertToJson("---").ShouldBe("null");
    }

    [Fact]
    public void CoreAndJsonSchemasUseTheirYamlResolutionRules()
    {
        // Core is the default schema.
        ConvertToJson("value: 0x1A").ShouldBe("{\"value\":26}");
        ConvertToJson("value: 0o17").ShouldBe("{\"value\":15}");
        ConvertToJson("value: -0x1A").ShouldBe("{\"value\":\"-0x1A\"}");
        JsonDocument.Parse(ConvertToJson("value: +0o17")).RootElement.GetProperty("value").GetString().ShouldBe("+0o17");
        ConvertToJson("value: 0X1A").ShouldBe("{\"value\":\"0X1A\"}");
        ConvertToJson("value: 0O17").ShouldBe("{\"value\":\"0O17\"}");

        // JSON schema leaves no implicit plain-string fallback. Values not matching its scalar
        // patterns are errors; JSON strings must be quoted or explicitly tagged.
        var jsonSchema = new YamlSerializerOptions { ScalarSchema = YamlScalarSchema.Json };

        foreach (var value in new[] { "hello", "0x1A", "0o17", "True", "~", "+42", "007", ".5" })
        {
            Should.Throw<YamlException>(() => ConvertToJson($"'value': {value}", jsonSchema));
        }

        Should.Throw<YamlException>(() => ConvertToJson("plain: 'text'", jsonSchema))
            .Message.ShouldContain("does not match the YAML 1.2 JSON schema");

        ConvertToJson("'value': 'hello'", jsonSchema).ShouldBe("{\"value\":\"hello\"}");
        ConvertToJson("'value': !!str hello", jsonSchema).ShouldBe("{\"value\":\"hello\"}");
        ConvertToJson("'value': true", jsonSchema).ShouldBe("{\"value\":true}");
        ConvertToJson("'value': null", jsonSchema).ShouldBe("{\"value\":null}");
        ConvertToJson("'value': 5.", jsonSchema).ShouldBe("{\"value\":5.0}");
        ConvertToJson("'value': 1e3", jsonSchema).ShouldBe("{\"value\":1e3}");
        ConvertToJson("'value': -0.25e+2", jsonSchema).ShouldBe("{\"value\":-0.25e+2}");
    }

    [Fact]
    public void PlainMergeLookingScalarDependsOnSchemaAndExplicitStringFormDoesNot()
    {
        var jsonSchema = new YamlSerializerOptions { ScalarSchema = YamlScalarSchema.Json };

        ConvertToJson("plain: {<<: 'value'}").ShouldBe("{\"plain\":{\"\\u003C\\u003C\":\"value\"}}");
        Should.Throw<YamlException>(() => ConvertToJson("'plain': {<<: 'value'}", jsonSchema));
        ConvertToJson("'plain': {'<<': 'value'}", jsonSchema)
            .ShouldBe("{\"plain\":{\"\\u003C\\u003C\":\"value\"}}");
        ConvertToJson("'plain': {!!str <<: 'value'}", jsonSchema)
            .ShouldBe("{\"plain\":{\"\\u003C\\u003C\":\"value\"}}");
    }

    [Fact]
    public void LooseFloatFormsResolveOnlyUnderCoreSchema()
    {
        ConvertToJson("value: .5").ShouldBe("{\"value\":0.5}");
        ConvertToJson("value: 5.").ShouldBe("{\"value\":5.0}");
        ConvertToJson("value: -.5").ShouldBe("{\"value\":-0.5}");

        var yamlOptions = new YamlSerializerOptions { ScalarSchema = YamlScalarSchema.Json };

        Should.Throw<YamlException>(() => ConvertToJson("'value': .5", yamlOptions));
        ConvertToJson("'value': 5.", yamlOptions).ShouldBe("{\"value\":5.0}");
        Should.Throw<YamlException>(() => ConvertToJson("'value': -.5", yamlOptions));
    }

    [Fact]
    public void PreservesNegativeZeroWhenProjectingIntegerScalars()
    {
        ConvertToJson("value: -0").ShouldBe("{\"value\":-0}");
        ConvertToJson("value: -00").ShouldBe("{\"value\":-0}");
    }

    [Fact]
    public void CoreSchemaResolvesVeryLargeHexIntegersExactly()
    {
        var yamlOptions = new YamlSerializerOptions { ScalarSchema = YamlScalarSchema.Core };

        ConvertToJson("value: 0xFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", yamlOptions)
            .ShouldBe("{\"value\":340282366920938463463374607431768211455}");
    }

    [Fact]
    public void CoreSchemaResolvesLongRadixIntegersWithoutLosingPrecision()
    {
        var digits = new string('7', 4096);
        var yamlOptions = new YamlSerializerOptions { ScalarSchema = YamlScalarSchema.Core };
        var expected = System.Numerics.BigInteger.Pow(8, digits.Length) - 1;

        ConvertToJson($"value: 0o{digits}", yamlOptions)
            .ShouldBe($"{{\"value\":{expected.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}");
    }

    [Fact]
    public void BothSchemasRejectSpecialFloats()
    {
        var jsonSchema = new YamlSerializerOptions { ScalarSchema = YamlScalarSchema.Json };
        foreach (var value in new[] { ".inf", "+.INF", "-.Inf", ".nan", "+.NaN", "-.NAN" })
        {
            Should.Throw<YamlException>(() => ConvertToJson($"value: {value}", jsonSchema));
        }

        foreach (var value in new[] { ".inf", "+.INF", "-.Inf", ".nan", ".NaN", ".NAN" })
        {
            Should.Throw<YamlException>(() => ConvertToJson($"value: {value}"));
        }

        foreach (var value in new[] { "+.NaN", "-.NAN" })
        {
            JsonDocument.Parse(ConvertToJson($"value: {value}")).RootElement.GetProperty("value").GetString().ShouldBe(value);
        }
    }

    [Fact]
    public void ExplicitNonSpecificTagForcesStringResolution()
    {
        ConvertToJson("'value': ! 12", new YamlSerializerOptions { ScalarSchema = YamlScalarSchema.Json })
            .ShouldBe("{\"value\":\"12\"}");
    }

    [Theory]
    [InlineData("1e999999999999999999999999")]
    [InlineData("1e-999999999999999999999999")]
    [InlineData("0.123456789012345678901234567890123456789")]
    public void PreservesFloatMagnitudeAndPrecisionExactly(string yamlScalar)
    {
        ConvertToJson($"value: {yamlScalar}").ShouldBe($"{{\"value\":{yamlScalar}}}");
    }

    [Fact]
    public void UnsupportedTagsAreAlwaysRejected()
    {
        Should.Throw<YamlException>(() => ConvertToJson("value: !Custom 123"))
            .Message.ShouldContain("not supported");
        Should.Throw<YamlException>(() => ConvertToJson("value: !Custom [1, 2]"))
            .Message.ShouldContain("not supported");
    }

    [Fact]
    public void BinaryAndTimestampTagsAreUnsupported()
    {
        Should.Throw<YamlException>(() => ConvertToJson("value: !!binary aGVsbG8=")).Message.ShouldContain("not supported");
        Should.Throw<YamlException>(() => ConvertToJson("value: !!timestamp 2026-01-01T00:00:00Z")).Message.ShouldContain("not supported");
    }

    [Fact]
    public void ValidatesTagsOnCollectionsAndSupportsYamlTagDirectives()
    {
        Should.Throw<YamlException>(() => ConvertToJson("value: !!str [one, two]"))
            .Message.ShouldContain("not supported on a sequence");
        Should.Throw<YamlException>(() => ConvertToJson("value: !!set {one: null}"))
            .Message.ShouldContain("not supported on a mapping");

        ConvertToJson("%TAG !e! tag:yaml.org,2002:\n---\nvalue: !e!int 42").ShouldBe("{\"value\":42}");
        ConvertToJson("%YAML 1.2\n---\nvalue: true").ShouldBe("{\"value\":true}");
        ConvertToJson("%YAML 1.1\n---\nvalue: yes", new YamlSerializerOptions
        {
            Compatibility = YamlCompatibility.Kubernetes,
        }).ShouldBe("{\"value\":true}");
    }

    [Fact]
    public void DoesNotApplyLocalScalarLengthLimits()
    {
        var value = new string('x', 10_000);
        ConvertToJson($"value: {value}").ShouldBe($"{{\"value\":\"{value}\"}}");
    }

    [Fact]
    public void HandlesDeepNestingUpToTheDefaultLimit()
    {
        const int depth = 60;
        var yaml = string.Concat(Enumerable.Repeat("- ", depth)) + "1";
        var element = YamlSerializer.Deserialize(yaml, TestJsonContext.Default.JsonElement);

        var current = element;
        for (var i = 0; i < depth; i++)
        {
            current = current[0];
        }

        current.GetInt32().ShouldBe(1);
    }

    private static string ConvertToJson(string yaml, YamlSerializerOptions? options = null)
    {
        var parser = new SVCSystems.Text.Json.Yaml.Internal.AliasExpandingParser(
            new Parser(new StringReader(yaml)),
            1_000_000);
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            YamlToJsonConverter.Convert(parser, writer, options);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    [JsonSerializable(typeof(JsonElement))]
    internal sealed partial class TestJsonContext : JsonSerializerContext;
}
