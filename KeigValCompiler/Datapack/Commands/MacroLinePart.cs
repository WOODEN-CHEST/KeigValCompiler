using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* A part of a macro line: text, written as it is, or a macro argument, written "$(<name>)", its name the key the
 * compound of the function's arguments holds it under. */
internal sealed class MacroLinePart
{
    // Internal fields.
    /* The text, or null for an argument. */
    internal string? Text { get; private init; }

    /* The argument's key, or null for text. */
    internal StorageKey? Argument { get; private init; }


    // Constructors.
    private MacroLinePart(string? text, StorageKey? argument)
    {
        Text = text;
        Argument = argument;
    }


    // Internal static methods.
    internal static MacroLinePart FromText(string text)
    {
        return new(text ?? throw new ArgumentNullException(nameof(text)), null);
    }

    internal static MacroLinePart FromArgument(StorageKey argument)
    {
        return new(null, argument ?? throw new ArgumentNullException(nameof(argument)));
    }


    // Internal methods.
    internal string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return Text ?? (CommandSyntax.MACRO_ARGUMENT_START + names.GetStorageKey(Argument!)
            + CommandSyntax.MACRO_ARGUMENT_END);
    }
}
