using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* A part of the message of "say": text, written as it is, or a function of the datapack, written as the identifier
 * it is called by, which the resolver gives, as a message telling operators which function to run names it. */
internal sealed class SayPart
{
    // Internal fields.
    /* The text, or null for a function. */
    internal string? Text { get; private init; }

    /* The function, or null for text. */
    internal DatapackFunction? Function { get; private init; }


    // Constructors.
    private SayPart(string? text, DatapackFunction? function)
    {
        Text = text;
        Function = function;
    }


    // Internal static methods.
    internal static SayPart FromText(string text)
    {
        return new(text ?? throw new ArgumentNullException(nameof(text)), null);
    }

    internal static SayPart FromFunction(DatapackFunction function)
    {
        return new(null, function ?? throw new ArgumentNullException(nameof(function)));
    }


    // Internal methods.
    internal string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return Text ?? names.GetFunctionName(Function!);
    }
}
