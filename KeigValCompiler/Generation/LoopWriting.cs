using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* A loop as it is being written: the datapack function each of its rounds runs as, which calls itself for the next
 * round, whether its body can return from the KGVL function, whether the branches' functions in its body tell its
 * round through the function's outcome register which way they ended it, and the functions its "continue"
 * statements run, made when first needed: the next round's start, running the iterators and, for a "do", the
 * condition's test, and the next round started from a branch's function. */
internal sealed class LoopWriting
{
    // Internal fields.
    internal LoweredLoop Loop { get; private init; }
    internal DatapackFunction Round { get; private init; }

    /* Whether the loop's body can return from the KGVL function, so that a round's value tells whether it did, 1,
     * or the loop ended, 0. */
    internal bool CanReturn { get; private init; }

    /* Whether a branch's function which ends a round puts into the outcome register whether it returned, so that
     * the round can tell a return from a "break" or a "continue". */
    internal bool UsesOutcome { get; private init; }

    /* Whether writing the loop met a "break" or a "continue" in a branch's function which needs the outcome
     * register, as its body can also return, when the outcome is not used: the loop is then written again using
     * it. */
    internal bool NeedsOutcome { get; set; } = false;

    /* The next round's start, as a "continue" in the round goes on, made when first needed. */
    internal DatapackFunction? Step { get; set; } = null;

    /* The next round started from a branch's function, which then tells its caller that the round has ended, made
     * when first needed. */
    internal DatapackFunction? Continuation { get; set; } = null;


    // Constructors.
    internal LoopWriting(LoweredLoop loop, DatapackFunction round, bool canReturn, bool usesOutcome)
    {
        Loop = loop ?? throw new ArgumentNullException(nameof(loop));
        Round = round ?? throw new ArgumentNullException(nameof(round));
        CanReturn = canReturn;
        UsesOutcome = usesOutcome;
    }
}
