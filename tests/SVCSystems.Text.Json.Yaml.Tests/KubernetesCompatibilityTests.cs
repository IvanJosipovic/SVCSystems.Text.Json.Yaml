using System.Text.Json;
using System.Text.Json.Serialization;
using SVCSystems.Text.Json.Yaml;

namespace SVCSystems.Text.Json.Yaml.Tests;

public partial class KubernetesCompatibilityTests
{
    private static readonly YamlSerializerOptions KubernetesOptions = new()
    {
        Compatibility = YamlCompatibility.Kubernetes,
    };

    [Theory]
    [InlineData("y", true)]
    [InlineData("Y", true)]
    [InlineData("yes", true)]
    [InlineData("YES", true)]
    [InlineData("on", true)]
    [InlineData("On", true)]
    [InlineData("n", false)]
    [InlineData("N", false)]
    [InlineData("no", false)]
    [InlineData("NO", false)]
    [InlineData("off", false)]
    [InlineData("OFF", false)]
    public void ResolvesKubernetesLegacyBooleans(string scalar, bool expected)
    {
        var value = Deserialize($"value: {scalar}");
        value.GetProperty("value").GetBoolean().ShouldBe(expected);
    }

    [Theory]
    [InlineData("0123", 83)]
    [InlineData("-0123", -83)]
    [InlineData("+0123", 83)]
    [InlineData("08", 8)]
    [InlineData("0o123", 83)]
    [InlineData("0x1A", 26)]
    [InlineData("-0x1A", -26)]
    [InlineData("0b10", 2)]
    [InlineData("-0b10", -2)]
    [InlineData("1_000", 1000)]
    [InlineData("0x_FF", 255)]
    [InlineData("0b_10", 2)]
    [InlineData("1__0", 10)]
    [InlineData("1_", 1)]
    [InlineData("012_3", 83)]
    public void ResolvesKubernetesIntegerForms(string scalar, int expected)
    {
        var value = Deserialize($"value: {scalar}");
        value.GetProperty("value").GetInt32().ShouldBe(expected);
    }

    [Fact]
    public void ProjectsKubernetesFloatKeysLikeGoYaml()
    {
        var value = Deserialize("1.5: fractional\n1.0: whole");
        value.GetProperty("1.5").GetString().ShouldBe("fractional");
        value.GetProperty("1").GetString().ShouldBe("whole");

        var options = new YamlSerializerOptions
        {
            Compatibility = YamlCompatibility.Kubernetes,
            DuplicateKeyHandling = YamlDuplicateKeyHandling.LastWins,
        };
        var lastWins = YamlSerializer.Deserialize("1.0: whole\n1e0: exponent",
            KubernetesJsonContext.Default.JsonElement, options);
        lastWins.GetProperty("1").GetString().ShouldBe("exponent");
    }

    [Fact]
    public void ResolvesMergeKeysWithKubernetesPrecedence()
    {
        var value = Deserialize("""
            first: &first {a: 1, shared: first}
            second: &second {a: 2, b: 2}
            target:
              shared: explicit
              <<: [*first, *second]
            """);

        var target = value.GetProperty("target");
        target.GetProperty("a").GetInt32().ShouldBe(1);
        target.GetProperty("b").GetInt32().ShouldBe(2);
        target.GetProperty("shared").GetString().ShouldBe("explicit");
    }

    [Fact]
    public void RejectsExcessiveMergeExpansionDepth()
    {
        var yaml = string.Concat(Enumerable.Repeat("{<<: ", 70))
            + "{}"
            + string.Concat(Enumerable.Repeat("}", 70));

        Should.Throw<YamlSerializationException>(() => Deserialize(yaml))
            .Message.ShouldContain("maximum merge expansion depth");
    }

    [Fact]
    public void DoesNotMergeQuotedMergeLookingKeys()
    {
        var value = Deserialize("""
            "<<": literal
            nested: {!!str <<: literal}
            """);

        value.GetProperty("<<").GetString().ShouldBe("literal");
        value.GetProperty("nested").GetProperty("<<").GetString().ShouldBe("literal");
    }

    [Fact]
    public void DecodesBinaryAndTimestampTagsLikeKubernetes()
    {
        var value = Deserialize("""
            value: !!binary aGk=
            binaryKey: {!!binary aGk=: nested}
            timestamp: 2026-01-01
            explicitTimestamp: !!timestamp 2026-01-01
            """);

        value.GetProperty("value").GetString().ShouldBe("hi");
        value.GetProperty("binaryKey").GetProperty("hi").GetString().ShouldBe("nested");
        value.GetProperty("timestamp").GetString().ShouldBe("2026-01-01");
        value.GetProperty("explicitTimestamp").GetString().ShouldBe("2026-01-01");
    }

    [Fact]
    public void KubernetesModeKeepsExplicitDuplicatePolicy()
    {
        Should.Throw<YamlSerializationException>(() => Deserialize("a: first\na: second"))
            .Message.ShouldContain("duplicate mapping key");
    }

    [Fact]
    public void LastWinsModeMatchesKubernetesDuplicateAndProjectedKeyBehavior()
    {
        var options = new YamlSerializerOptions
        {
            Compatibility = YamlCompatibility.Kubernetes,
            DuplicateKeyHandling = YamlDuplicateKeyHandling.LastWins,
        };
        var value = YamlSerializer.Deserialize("1: int\n\"1\": string\na: first\na: second",
            KubernetesJsonContext.Default.JsonElement, options);

        value.GetProperty("1").GetString().ShouldBe("string");
        value.GetProperty("a").GetString().ShouldBe("second");
    }

    [Theory]
    [InlineData("value: !!bool yes", "true")]
    [InlineData("value: !!int 0777", "511")]
    [InlineData("value: !!float 1", "1.0")]
    [InlineData("value: !!timestamp 2026-01-01T00:00:00Z", "\"2026-01-01T00:00:00Z\"")]
    public void MatchesKubernetesExplicitTags(string yaml, string expectedJsonValue)
    {
        Deserialize(yaml).GetProperty("value").GetRawText().ShouldBe(expectedJsonValue);
    }

    [Theory]
    [InlineData("value: NULL", "null")]
    [InlineData("value: Null", "null")]
    [InlineData("value: ~", "null")]
    [InlineData("value:", "null")]
    public void MatchesKubernetesNullForms(string yaml, string expectedJsonValue)
    {
        Deserialize(yaml).GetProperty("value").GetRawText().ShouldBe(expectedJsonValue);
    }

    [Fact]
    public void MatchesKubernetesProjectedKeyAndBinaryBehavior()
    {
        var value = Deserialize("""
            true: bool
            01: leading
            08: decimal
            invalidUtf8: !!binary /w==
            """);

        value.GetProperty("true").GetString().ShouldBe("bool");
        value.GetProperty("1").GetString().ShouldBe("leading");
        value.GetProperty("8").GetString().ShouldBe("decimal");
        value.GetProperty("invalidUtf8").GetString().ShouldBe("\uFFFD");
        Should.Throw<YamlSerializationException>(() => Deserialize("value: !!binary invalid"));
    }

    [Fact]
    public void DoesNotChangeYaml12Defaults()
    {
        var value = YamlSerializer.Deserialize("value: yes\noctal: 0123\n",
            KubernetesJsonContext.Default.JsonElement);

        value.GetProperty("value").GetString().ShouldBe("yes");
        value.GetProperty("octal").GetInt32().ShouldBe(123);
        var ordinary = YamlSerializer.Deserialize(
            "target: {<<: literal}",
            KubernetesJsonContext.Default.JsonElement);
        ordinary.GetProperty("target").GetProperty("<<").GetString().ShouldBe("literal");
    }

    private static JsonElement Deserialize(string yaml)
    {
        return YamlSerializer.Deserialize(yaml, KubernetesJsonContext.Default.JsonElement, KubernetesOptions)!;
    }

    [JsonSerializable(typeof(JsonElement))]
    internal sealed partial class KubernetesJsonContext : JsonSerializerContext;
}
