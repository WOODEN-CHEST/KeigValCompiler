using System.Runtime.CompilerServices;

namespace KeigValCompiler.Datapack.Storage;

/* A key of a compound in the main storage: a fixed one, which the runtime names, such as "Stack", or a generated
 * one, which is only an identity with a name for messages, and which the resolver names as spec/naming.md
 * describes. Two fixed keys of one name are the same key, and a generated key is only itself. A fixed key's name
 * holds only ASCII letters, digits and '_', as a generated one does, so that an NBT path, SNBT and a macro
 * argument all read it whole and unquoted, whatever it starts with. */
internal sealed class StorageKey
{
    // Static fields.
    private const char UNDERSCORE = '_';


    // Internal fields.
    /* The name of a fixed key, or null for a generated one. */
    internal string? FixedName { get; private init; }
    internal string DebugName { get; private init; }
    internal bool IsGenerated => FixedName == null;


    // Constructors.
    private StorageKey(string? fixedName, string debugName)
    {
        FixedName = fixedName;
        DebugName = debugName;
    }


    // Internal static methods.
    internal static StorageKey CreateFixed(string name)
    {
        ArgumentNullException.ThrowIfNull(name, nameof(name));
        if ((name.Length == 0) || !name.All(character => char.IsAsciiLetterOrDigit(character)
            || (character == UNDERSCORE)))
        {
            throw new ArgumentException($"\"{name}\" holds what a key's name may not, so an NBT path, SNBT or a "
                + "macro argument would not read it whole.", nameof(name));
        }
        return new(name, name);
    }

    internal static StorageKey CreateGenerated(string debugName)
    {
        return new(null, debugName ?? throw new ArgumentNullException(nameof(debugName)));
    }


    // Inherited methods.
    public override bool Equals(object? obj)
    {
        return ReferenceEquals(this, obj)
            || ((obj is StorageKey Other) && (FixedName != null) && (FixedName == Other.FixedName));
    }

    public override int GetHashCode()
    {
        return (FixedName != null) ? FixedName.GetHashCode() : RuntimeHelpers.GetHashCode(this);
    }

    public override string ToString() => DebugName;
}
