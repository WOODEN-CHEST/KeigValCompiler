using System.Globalization;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "store result|success storage <place> int <scale>": puts the result of what follows, or whether it succeeded,
 * times the scale, as an int tag into a place of the main storage. */
internal sealed class StoreStorageClause : ExecuteClause
{
    // Internal fields.
    internal StoreKind Kind { get; private init; }
    internal StoragePlace Target { get; private init; }
    internal int Scale { get; private init; }
    internal override bool CanEndCommand => false;


    // Constructors.
    internal StoreStorageClause(StoreKind kind, StoragePlace target, int scale)
    {
        Kind = kind;
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Scale = scale;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.STORE, GetWord(Kind),
            Target.Write(names), CommandSyntax.TAG_TYPE_INT, Scale.ToString(CultureInfo.InvariantCulture));
    }
}
