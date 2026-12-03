using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "data remove storage <place>": removes the tag at a place of the main storage, such as the last frame on the
 * stack, "Stack[-1]". */
internal sealed class DataRemoveCommand : DatapackCommand
{
    // Internal fields.
    internal StoragePlace Place { get; private init; }


    // Constructors.
    internal DataRemoveCommand(StoragePlace place)
    {
        Place = place ?? throw new ArgumentNullException(nameof(place));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.DATA, CommandSyntax.REMOVE,
            Place.Write(names));
    }
}
