namespace SVCSystems.Text.Json.Yaml;

/// <summary>Represents an error encountered while parsing or converting YAML.</summary>
public sealed class YamlSerializationException : Exception
{
    /// <summary>Initializes a new exception with a message.</summary>
    public YamlSerializationException(string message)
        : this(message, null, null, null, null, null)
    {
    }

    /// <summary>Initializes a new exception with a message and inner exception.</summary>
    public YamlSerializationException(string message, Exception? innerException)
        : this(message, innerException, null, null, null, null)
    {
    }

    internal YamlSerializationException(
        string message,
        Exception? innerException,
        long? line,
        long? column,
        long? endLine,
        long? endColumn)
        : base(message, innerException)
    {
        Line = line;
        Column = column;
        EndLine = endLine;
        EndColumn = endColumn;
    }

    /// <summary>Gets the zero-based starting line, when known.</summary>
    public long? Line { get; }

    /// <summary>Gets the zero-based starting column, when known.</summary>
    public long? Column { get; }

    /// <summary>Gets the zero-based ending line, when known.</summary>
    public long? EndLine { get; }

    /// <summary>Gets the zero-based ending column, when known.</summary>
    public long? EndColumn { get; }
}
