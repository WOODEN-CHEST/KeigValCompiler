using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "data modify storage <place> set|append <source>": changes the tag at a place of the main storage, setting it,
 * or appending to the list there, from a source which each kind of this command writes. */
internal abstract class DataModifyCommand : DatapackCommand
{
    // Internal fields.
    internal StoragePlace Target { get; private init; }
    internal DataModification Modification { get; private init; }


    // Constructors.
    protected DataModifyCommand(StoragePlace target, DataModification modification)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Modification = modification;
    }


    // Protected methods.
    /* What the tag is set to or appended from, as the command's last arguments. */
    protected abstract string WriteSource(IDatapackNameResolver names);


    // Private static methods.
    private static string GetWord(DataModification modification)
    {
        return modification switch
        {
            DataModification.Set => CommandSyntax.SET,
            DataModification.Append => CommandSyntax.APPEND,
            _ => throw new InvalidOperationException($"{modification} is not a change of a tag.")
        };
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.DATA, CommandSyntax.MODIFY,
            Target.Write(names), GetWord(Modification), WriteSource(names));
    }
}
