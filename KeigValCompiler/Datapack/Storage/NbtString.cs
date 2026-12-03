using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Text;

namespace KeigValCompiler.Datapack.Storage;

/* A string tag, written quoted and escaped as the game's own SNBT writer does it, so that SNBT reads back the same
 * text. */
internal sealed class NbtString : NbtValue
{
    // Internal fields.
    internal string Value { get; private init; }


    // Constructors.
    internal NbtString(string value)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return TextComponentWriter.Quote(Value);
    }
}
