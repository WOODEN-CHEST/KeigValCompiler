using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "if|unless data storage <the main storage> <path>": passes when the main storage holds a tag at a place, or, with
 * a match of the storage's root, "{<key>:<value>}", when the key at its root holds the value, as the game compares
 * them, a compound holding at least the entries given and a list at least the elements, any other tag being equal;
 * for "unless", when it does not. An "execute" may end with it. */
internal sealed class DataConditionClause : ExecuteClause
{
    // Internal fields.
    internal ExecuteTest Test { get; private init; }

    /* The place which has to hold a tag, or null for a match of the root. */
    internal StoragePlace? Place { get; private init; }

    /* For a match of the root, the key at the root, and the value it has to hold; null otherwise. */
    internal StorageKey? RootKey { get; private init; }
    internal NbtValue? RootValue { get; private init; }

    internal override bool CanEndCommand => true;


    // Constructors.
    /* A test of whether a place of the main storage holds a tag. */
    internal DataConditionClause(ExecuteTest test, StoragePlace place)
    {
        Test = test;
        Place = place ?? throw new ArgumentNullException(nameof(place));
    }

    /* A test of whether a key at the root of the main storage holds a value. */
    internal DataConditionClause(ExecuteTest test, StorageKey rootKey, NbtValue rootValue)
    {
        Test = test;
        RootKey = rootKey ?? throw new ArgumentNullException(nameof(rootKey));
        RootValue = rootValue ?? throw new ArgumentNullException(nameof(rootValue));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        string Source = (Place != null) ? Place.Write(names)
            : string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.STORAGE, names.GetMainStorage(),
                CommandSyntax.COMPOUND_START + names.GetStorageRoot(RootKey!) + CommandSyntax.COMPOUND_KEY_SEPARATOR
                + RootValue!.Write(names) + CommandSyntax.COMPOUND_END);
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, GetWord(Test), CommandSyntax.DATA, Source);
    }
}
