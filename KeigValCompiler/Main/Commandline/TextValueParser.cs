using System.Diagnostics.CodeAnalysis;

namespace KeigValCompiler.Main.Commandline;

/* Takes the text given for an argument as it is, for an argument whose value is checked later, where more is
 * known about it, as a project's setting is checked with the value its file gives. */
internal class TextValueParser : ICommandlineValueParser<string>
{
    // Inherited methods.
    public bool TryParseValue(string text,
        CommandlineArgument argument,
        CommandlineParsingContext context,
        [MaybeNullWhen(false)] out string value)
    {
        ArgumentNullException.ThrowIfNull(text, nameof(text));
        ArgumentNullException.ThrowIfNull(argument, nameof(argument));
        ArgumentNullException.ThrowIfNull(context, nameof(context));

        value = text;
        return true;
    }
}
