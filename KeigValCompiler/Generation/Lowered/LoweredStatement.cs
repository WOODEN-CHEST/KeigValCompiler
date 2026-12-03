using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* A statement of a function lowered into the intermediate form, which works on registers, each a score: setting
 * one to a constant, copying one into another, adding a constant to one, an operation between two, setting one
 * to the truth of a condition, sending a message, calling a function, returning, keeping registers in a frame of
 * the stack and reading them back, and the statements of control flow: "if", loops, "break" and "continue". Each
 * names every register it reads and every one it gives a value, so that what reads the form sees every use of a
 * register. A statement holding blocks of its own, as a call holds the statements giving its arguments and an
 * "if" its branches, names only what it does itself, and the blocks' statements name theirs. */
internal abstract class LoweredStatement
{
    // Internal fields.
    /* Every register the statement reads, which it reads before giving any a value. */
    internal abstract IEnumerable<Register> Reads { get; }

    /* Every register the statement gives a value. */
    internal abstract IEnumerable<Register> Writes { get; }

    /* Every block the statement holds, none for a statement holding none. */
    internal virtual IEnumerable<LoweredBlock> Blocks => Array.Empty<LoweredBlock>();
}
