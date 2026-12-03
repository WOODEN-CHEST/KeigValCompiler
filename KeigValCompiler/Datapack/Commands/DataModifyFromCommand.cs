using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "data modify storage <place> set|append from storage <source>": sets the tag at a place of the main storage to
 * a copy of the tag at another place of it, or appends the copy to the list there. */
internal sealed class DataModifyFromCommand : DataModifyCommand
{
    // Internal fields.
    internal StoragePlace Source { get; private init; }


    // Constructors.
    internal DataModifyFromCommand(StoragePlace target, DataModification modification, StoragePlace source)
        : base(target, modification)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
    }


    // Inherited methods.
    protected override string WriteSource(IDatapackNameResolver names)
    {
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.FROM, Source.Write(names));
    }
}
