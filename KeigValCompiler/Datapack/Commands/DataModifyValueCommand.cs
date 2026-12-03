using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "data modify storage <place> set|append value <SNBT>": sets the tag at a place of the main storage to a value
 * known when compiling, or appends the value to the list there. */
internal sealed class DataModifyValueCommand : DataModifyCommand
{
    // Internal fields.
    internal NbtValue Value { get; private init; }


    // Constructors.
    internal DataModifyValueCommand(StoragePlace target, DataModification modification, NbtValue value)
        : base(target, modification)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }


    // Inherited methods.
    protected override string WriteSource(IDatapackNameResolver names)
    {
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.VALUE, Value.Write(names));
    }
}
