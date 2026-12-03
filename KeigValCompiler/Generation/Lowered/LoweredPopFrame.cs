using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Removes the current frame, the last on the stack, once nothing kept in it is read again. */
internal sealed class LoweredPopFrame : LoweredStatement
{
    // Internal fields.
    internal override IEnumerable<Register> Reads => Array.Empty<Register>();
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();
}
