using System.Globalization;
using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Storage;

/* An int tag, written as its digits, which SNBT reads as an int. */
internal sealed class NbtInt : NbtValue
{
    // Internal fields.
    internal int Value { get; private init; }


    // Constructors.
    internal NbtInt(int value)
    {
        Value = value;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return Value.ToString(CultureInfo.InvariantCulture);
    }
}
