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
            line = Math.Max(0, exception.Start.Line - 1);
            column = Math.Max(0, exception.Start.Column - 1);
        }

        if (exception.End != Mark.Empty)
        {
            endLine = Math.Max(0, exception.End.Line - 1);
            endColumn = Math.Max(0, exception.End.Column - 1);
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
