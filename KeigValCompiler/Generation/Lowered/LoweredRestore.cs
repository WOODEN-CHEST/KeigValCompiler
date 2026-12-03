using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Generation.Lowered;

/* Gives a register back the value kept under a key of the current frame, the last on the stack, after a call
 * which can have changed the register. */
internal sealed class LoweredRestore : LoweredStatement
{
    // Internal fields.
    internal Register Register { get; private init; }
    internal StorageKey Key { get; private init; }
    internal override IEnumerable<Register> Reads => Array.Empty<Register>();
    internal override IEnumerable<Register> Writes => new[] { Register };


    // Constructors.
    internal LoweredRestore(Register register, StorageKey key)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
        Key = key ?? throw new ArgumentNullException(nameof(key));
    }
}
