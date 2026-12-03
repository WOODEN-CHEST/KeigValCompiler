using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "data modify storage <place> set|append string storage <source>": sets the tag at a place of the main storage to
 * a string tag of the text of the tag at another place of it, or appends that to the list there. A string's text
 * is its value, and a number's its SNBT: an int's digits, and any other number's with its suffix. */
internal sealed class DataModifyStringCommand : DataModifyCommand
{
    // Internal fields.
    internal StoragePlace Source { get; private init; }


    // Constructors.
    internal DataModifyStringCommand(StoragePlace target, DataModification modification, StoragePlace source)
        : base(target, modification)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
    }


    // Inherited methods.
    protected override string WriteSource(IDatapackNameResolver names)
    {
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.STRING, Source.Write(names));
    }
}
