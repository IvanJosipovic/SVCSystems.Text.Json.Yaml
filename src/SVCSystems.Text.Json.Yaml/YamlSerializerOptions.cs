namespace SVCSystems.Text.Json.Yaml;

/// <summary>
/// YAML specific serialization settings.
/// </summary>
/// <remarks>
/// This type owns only YAML formatting and parsing concerns. Everything that concerns .NET
/// object mapping (property naming, converters, polymorphism, reference handling, null
/// handling, number handling and so on) is owned by
/// <see cref="System.Text.Json.JsonSerializerOptions"/> and is intentionally not duplicated
/// here.
/// <para>
/// Instances are not thread safe for mutation, but all properties may be read concurrently
/// once the instance is no longer modified.
/// </para>
/// </remarks>
public sealed class YamlSerializerOptions
{
    /// <summary>The default indentation applied when no options are supplied.</summary>
    internal const int DefaultIndentSize = 2;

    /// <summary>The default preferred line width of the emitter.</summary>
    internal const int DefaultWidth = int.MaxValue;

    /// <summary>The default maximum length of a simple (single line) mapping key.</summary>
    internal const int DefaultMaxSimpleKeyLength = 1024;

    private int _indentation = DefaultIndentSize;
    private YamlScalarSchema _scalarSchema = YamlScalarSchema.Core;
    private YamlCompatibility _compatibility;
    private int _width = DefaultWidth;
    private int _maxSimpleKeyLength = DefaultMaxSimpleKeyLength;
    private string _newLine = Environment.NewLine;
    private YamlDuplicateKeyHandling _duplicateKeyHandling;

    /// <summary>
    /// Gets or sets the YAML interpretation profile. The default is
    /// <see cref="YamlCompatibility.Yaml12"/>.
    /// </summary>
    public YamlCompatibility Compatibility
    {
        get => _compatibility;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The YAML compatibility profile is not valid.");
            }

            _compatibility = value;
        }
    }

    /// <summary>
    /// Gets or sets how duplicate mapping keys are handled. The default is <see cref="YamlDuplicateKeyHandling.Reject"/>.
    /// </summary>
    public YamlDuplicateKeyHandling DuplicateKeyHandling
    {
        get => _duplicateKeyHandling;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The duplicate-key handling mode is not valid.");
            }

            _duplicateKeyHandling = value;
        }
    }

    /// <summary>
    /// Gets or sets the number of spaces used to indent nested block collections, mirroring
    /// <see cref="System.Text.Json.JsonSerializerOptions.IndentSize"/>. Valid values are 1 to 9,
    /// a limit imposed by this library. YAML 1.2.2's single-digit indentation indicator grammar
    /// does not cap block collection indentation. There is intentionally no <c>IndentCharacter</c>
    /// option: YAML forbids tab characters for indentation, so indentation is always spaces.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not between 1 and 9.</exception>
    public int IndentSize
    {
        get => _indentation;
        set
        {
            if (value is < 1 or > 9)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "YAML indent size must be between 1 and 9.");
            }

            _indentation = value;
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether an explicit document start marker (<c>---</c>) is
    /// emitted before the YAML document.
    /// </summary>
    public bool EmitDocumentStart { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether mappings and sequences are emitted in flow style
    /// (<c>{a: 1}</c>, <c>[1, 2]</c>) instead of block style.
    /// </summary>
    public bool UseFlowStyle { get; set; }

    /// <summary>
    /// Gets or sets the schema used to resolve unquoted YAML scalars when deserializing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not a defined <see cref="YamlScalarSchema"/>.</exception>
    public YamlScalarSchema ScalarSchema
    {
        get => _scalarSchema;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The scalar schema is not valid.");
            }

            _scalarSchema = value;
        }
    }

    /// <summary>
    /// Gets or sets the preferred line width in characters before the emitter folds long
    /// scalars. Must be at least 1. The default is <see cref="int.MaxValue"/>, matching YamlDotNet.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is less than 1.</exception>
    public int Width
    {
        get => _width;
        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Width must be at least 1.");
            }

            _width = value;
        }
    }

    /// <summary>
    /// Gets or sets the maximum length of a mapping key that may be written as a simple (single
    /// line) key; longer keys are written as explicit <c>? key</c> entries. Must be at least 1.
    /// The default is 1024, matching YamlDotNet.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is less than 1.</exception>
    public int MaxSimpleKeyLength
    {
        get => _maxSimpleKeyLength;
        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "MaxSimpleKeyLength must be at least 1.");
            }

            _maxSimpleKeyLength = value;
        }
    }

    /// <summary>
    /// Gets or sets the line break sequence used by the emitter. The default is
    /// <see cref="Environment.NewLine"/>, matching <see cref="System.Text.Json.JsonWriterOptions.NewLine"/>.
    /// Only <c>"\n"</c> and <c>"\r\n"</c> are valid, exactly like System.Text.Json; both are
    /// valid YAML line breaks.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not <c>"\n"</c> or <c>"\r\n"</c>.</exception>
    public string NewLine
    {
        get => _newLine;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            if (value is not ("\n" or "\r\n"))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The newline sequence must be \"\\n\" or \"\\r\\n\".");
            }

            _newLine = value;
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether block sequence entries are indented relative to
    /// their parent mapping key. The default is <see langword="false"/> (YamlDotNet's "indentless"
    /// sequences, which are valid YAML but visually aligned with the key).
    /// </summary>
    public bool IndentedSequences { get; set; }

    private YamlStringStyle _stringStyle;

    /// <summary>
    /// Gets or sets the preferred style for emitted string scalars. The default is
    /// <see cref="YamlStringStyle.Auto"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not a defined <see cref="YamlStringStyle"/>.</exception>
    public YamlStringStyle StringStyle
    {
        get => _stringStyle;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The string style is not valid.");
            }

            _stringStyle = value;
        }
    }

    /// <summary>
    /// Creates a copy of the options with the same values.
    /// </summary>
    internal YamlSerializerOptions Clone()
    {
        return new YamlSerializerOptions
        {
            IndentSize = IndentSize,
            EmitDocumentStart = EmitDocumentStart,
            UseFlowStyle = UseFlowStyle,
            Compatibility = Compatibility,
            DuplicateKeyHandling = DuplicateKeyHandling,
            ScalarSchema = ScalarSchema,
            Width = Width,
            MaxSimpleKeyLength = MaxSimpleKeyLength,
            NewLine = NewLine,
            IndentedSequences = IndentedSequences,
            StringStyle = StringStyle,
        };
    }
}
