namespace SVCSystems.Text.Json.Yaml;

/// <summary>Defines the YAML interpretation profile used during serialization and deserialization.</summary>
public enum YamlCompatibility
{
    /// <summary>Use YAML 1.2.2 semantics. This is the default.</summary>
    Yaml12 = 0,

    /// <summary>Use the YAML-to-JSON behavior of kubectl and the Kubernetes Go libraries.</summary>
    Kubernetes = 1,
}
