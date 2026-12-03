using System.Globalization;
using System.Text;
using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Storage;

/* A place in the main storage, as an NBT path from a key at the storage's root through the keys of the compounds
 * below it and the indexes of lists, such as "Stack[-1].<key>", a key of the last frame on the stack. A command
 * refers to it as "storage <the main storage> <path>". A place does not change: each step makes a new one. */
internal sealed class StoragePlace
{
    // Internal fields.
    internal StorageKey Root { get; private init; }


    // Private fields.
    /* The steps after the root, in order: a key of a compound, its index unused, or, with no key, an index of a
     * list. */
    private readonly (StorageKey? Key, int Index)[] _steps;


    // Constructors.
    internal StoragePlace(StorageKey root) : this(root, Array.Empty<(StorageKey? Key, int Index)>()) { }

    private StoragePlace(StorageKey root, (StorageKey? Key, int Index)[] steps)
    {
        Root = root ?? throw new ArgumentNullException(nameof(root));
        _steps = steps;
    }


    // Internal methods.
    /* The place of a key of the compound at this place. */
    internal StoragePlace Key(StorageKey key)
    {
        ArgumentNullException.ThrowIfNull(key, nameof(key));
        return new(Root, _steps.Append((key, 0)).ToArray());
    }

    /* The place of an element of the list at this place, counted from the list's start, or from its end when the
     * index is negative, -1 being the last element. */
    internal StoragePlace Element(int index)
    {
        return new(Root, _steps.Append(((StorageKey?)null, index)).ToArray());
    }

    /* The place as an NBT path, its keys named by the resolver. */
    internal string WritePath(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        StringBuilder Path = new(names.GetStorageRoot(Root));
        foreach ((StorageKey? Key, int Index) in _steps)
        {
            if (Key != null)
            {
                Path.Append(CommandSyntax.PATH_KEY_SEPARATOR).Append(names.GetStorageKey(Key));
            }
            else
            {
                Path.Append(CommandSyntax.PATH_INDEX_START).Append(Index.ToString(CultureInfo.InvariantCulture))
                    .Append(CommandSyntax.PATH_INDEX_END);
            }
        }
        return Path.ToString();
    }

    /* How a command refers to the place: "storage <the main storage> <path>". */
    internal string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.STORAGE, names.GetMainStorage(),
            WritePath(names));
    }
}
