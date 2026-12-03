using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Generation.Lowered;

/* Keeps a register's value under a key of the current frame, the last on the stack, before a call which can
 * change the register. */
internal sealed class LoweredSave : LoweredStatement
{
    // Internal fields.
    internal Register Register { get; private init; }
    internal StorageKey Key { get; private init; }
    internal override IEnumerable<Register> Reads => new[] { Register };
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();


    // Constructors.
    internal LoweredSave(Register register, StorageKey key)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
        Key = key ?? throw new ArgumentNullException(nameof(key));
    }
}
