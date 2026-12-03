using System.Globalization;
using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* "return <value>": ends the function, which returns the value. */
internal sealed class ReturnValueCommand : DatapackCommand
{
    // Internal fields.
    internal int Value { get; private init; }


    // Constructors.
    internal ReturnValueCommand(int value)
    {
        Value = value;
    }


    // Inherited methods.
    /* Nothing: a return of a value costs nothing. */
    internal override long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        return 0;
    }

    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.RETURN,
            Value.ToString(CultureInfo.InvariantCulture));
    }
}
