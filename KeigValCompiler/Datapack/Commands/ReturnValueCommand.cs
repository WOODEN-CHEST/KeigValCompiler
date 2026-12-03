using System.Globalization;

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
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.RETURN,
            Value.ToString(CultureInfo.InvariantCulture));
    }
}
