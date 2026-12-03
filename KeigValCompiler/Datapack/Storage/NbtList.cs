using System.Text;
using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Storage;

/* A list tag: its elements, all of one kind, written in the order given. An empty list is "[]". */
internal sealed class NbtList : NbtValue
{
    // Internal fields.
    internal IReadOnlyList<NbtValue> Elements => _elements;


    // Private fields.
    private readonly NbtValue[] _elements;


    // Constructors.
    internal NbtList(params NbtValue[] elements)
    {
        ArgumentNullException.ThrowIfNull(elements, nameof(elements));
        if (elements.Contains(null))
        {
            throw new ArgumentNullException(nameof(elements));
        }
        if (elements.Select(element => element.GetType()).Distinct().Count() > 1)
        {
            throw new ArgumentException("A list's elements are all of one kind.", nameof(elements));
        }
        _elements = elements.ToArray();
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        StringBuilder Text = new();
        Text.Append(CommandSyntax.LIST_START);
        for (int Index = 0; Index < _elements.Length; Index++)
        {
            if (Index > 0)
            {
                Text.Append(CommandSyntax.LIST_ELEMENT_SEPARATOR);
            }
            Text.Append(_elements[Index].Write(names));
        }
        Text.Append(CommandSyntax.LIST_END);
        return Text.ToString();
    }
}
