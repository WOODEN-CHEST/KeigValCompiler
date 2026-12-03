using System.Globalization;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "data get storage <place> [<scale>]": its result is the tag at a place of the main storage as a number. With no
 * scale, that is a number rounded down, and the size of a list, a compound or a string; with a scale, only a
 * number times the scale, rounded down. It fails when there is no tag at the place. */
internal sealed class DataGetCommand : DatapackCommand
{
    // Internal fields.
    internal StoragePlace Place { get; private init; }

    /* What the number is multiplied by, or null for none. */
    internal int? Scale { get; private init; }


    // Constructors.
    internal DataGetCommand(StoragePlace place, int? scale)
    {
        Place = place ?? throw new ArgumentNullException(nameof(place));
        Scale = scale;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        string Text = string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.DATA, CommandSyntax.GET,
            Place.Write(names));
        return (Scale == null) ? Text : string.Join(CommandSyntax.ARGUMENT_SEPARATOR, Text,
            Scale.Value.ToString(CultureInfo.InvariantCulture));
    }
}
