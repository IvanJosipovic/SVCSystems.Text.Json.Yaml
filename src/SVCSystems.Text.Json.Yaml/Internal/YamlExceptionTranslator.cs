using YamlDotNet.Core;

namespace SVCSystems.Text.Json.Yaml.Internal;

internal static class YamlExceptionTranslator
{
    public static YamlSerializationException Translate(YamlException exception)
    {
        long? line = null;
        long? column = null;
        long? endLine = null;
        long? endColumn = null;

        if (exception.Start != Mark.Empty)
        {
            line = exception.Start.Line;
            column = exception.Start.Column;
        }

        if (exception.End != Mark.Empty)
        {
            endLine = exception.End.Line;
            endColumn = exception.End.Column;
        }

        return new YamlSerializationException(
            exception.Message,
            exception,
            line,
            column,
            endLine,
            endColumn);
    }
}
