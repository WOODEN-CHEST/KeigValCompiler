using System.Text;
using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Storage;

/* A compound tag: its entries, each a key of the main storage's compounds and a value, written in the order
 * given, each key once. An empty compound is "{}". */
internal sealed class NbtCompound : NbtValue
{
    // Internal fields.
    internal IReadOnlyList<(StorageKey Key, NbtValue Value)> Entries => _entries;


    // Private fields.
    private readonly (StorageKey Key, NbtValue Value)[] _entries;


    // Constructors.
    internal NbtCompound(params (StorageKey Key, NbtValue Value)[] entries)
    {
        ArgumentNullException.ThrowIfNull(entries, nameof(entries));
        if (entries.Any(entry => (entry.Key == null) || (entry.Value == null)))
        {
            throw new ArgumentNullException(nameof(entries));
        }
        if (entries.Select(entry => entry.Key).Distinct().Count() != entries.Length)
        {
            throw new ArgumentException("A compound holds each key once.", nameof(entries));
        }
        _entries = entries.ToArray();
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        StringBuilder Text = new();
        Text.Append(CommandSyntax.COMPOUND_START);
        for (int Index = 0; Index < _entries.Length; Index++)
        {
            if (Index > 0)
            {
                Text.Append(CommandSyntax.COMPOUND_ENTRY_SEPARATOR);
            }
            Text.Append(names.GetStorageKey(_entries[Index].Key)).Append(CommandSyntax.COMPOUND_KEY_SEPARATOR)
                .Append(_entries[Index].Value.Write(names));
        }
        Text.Append(CommandSyntax.COMPOUND_END);
        return Text.ToString();
    }
}
