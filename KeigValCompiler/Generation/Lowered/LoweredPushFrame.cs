using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Puts a new frame, an empty compound, at the end of the stack, the main storage's list "Stack", as
 * spec/control_flow.md describes it, so that the function's registers can be kept in it across the calls which
 * can lead back into the function. The frame at the end of the stack is the current one until it is removed. */
internal sealed class LoweredPushFrame : LoweredStatement
{
    // Internal fields.
    internal override IEnumerable<Register> Reads => Array.Empty<Register>();
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();
}
