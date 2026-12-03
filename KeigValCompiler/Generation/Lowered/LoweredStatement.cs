using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* A statement of a function lowered into the intermediate form, which works on registers, each a score: setting
 * one to a constant, copying one into another, adding a constant to one, an operation between two, setting one
 * to the truth of a condition, sending a message, calling a function, returning, and keeping registers in a frame
 * of the stack and reading them back. Each names every register it reads and every one it gives a value, so that
 * what reads the form sees every use of a register. A statement holding a block of its own, as a call holds the
 * statements giving its arguments, names only what it does itself, and the block's statements name theirs. */
internal abstract class LoweredStatement
{
    // Internal fields.
    /* Every register the statement reads, which it reads before giving any a value. */
    internal abstract IEnumerable<Register> Reads { get; }

    /* Every register the statement gives a value. */
    internal abstract IEnumerable<Register> Writes { get; }
}
