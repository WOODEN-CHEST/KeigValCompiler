namespace KeigValCompiler.Generation;

/* Where code of the intermediate form is being written, which decides how its "return", "break" and "continue" are
 * written and what a datapack function's value means to its caller:
 * - the KGVL function's own datapack function, and a branch's function which always leaves and is called with
 *   "return run", standing for the rest of it: a "return" gives the KGVL function's value as that function's;
 * - a loop's round, and such a branch's function in it: a "return" puts the value into the returned value register
 *   and returns 1, a "break" returns 0, and a "continue" starts the next round as the end of the body does;
 * - a branch's function called with "if function", or run by "return run" where its caller's value is read, which
 *   returns 1 for each way it leaves, after putting what its caller needs into the returned value, or the outcome
 *   register, and ends without a "return" when it reaches its end, which "if function" takes as 0;
 * - a function whose code never leaves, whose value nothing reads. */
internal sealed class WritingContext
{
    // Internal fields.
    /* Whether a "return" gives the KGVL function's value as the datapack function's own. */
    internal bool IsValueReturned { get; private init; }

    /* Whether the datapack function tells its caller with its value that it left, which it then gives as 1. */
    internal bool IsSignalling { get; private init; }

    /* Whether "break" and "continue" end the loop's round directly, in the round's function or one standing for its
     * rest. */
    internal bool IsLoopRound { get; private init; }

    /* The innermost loop around the code, or null for code in no loop. */
    internal LoopWriting? Loop { get; private init; }


    // Constructors.
    private WritingContext(bool isValueReturned, bool isSignalling, bool isLoopRound, LoopWriting? loop)
    {
        IsValueReturned = isValueReturned;
        IsSignalling = isSignalling;
        IsLoopRound = isLoopRound;
        Loop = loop;
    }


    // Internal static methods.
    /* The KGVL function's own datapack function. */
    internal static WritingContext ForEntry() => new(true, false, false, null);

    /* A loop's round. */
    internal static WritingContext ForRound(LoopWriting loop)
    {
        return new(false, false, true, loop ?? throw new ArgumentNullException(nameof(loop)));
    }


    // Internal methods.
    /* A branch's function inside this code, called with "if function", or run by "return run" where this code's
     * value is read. */
    internal WritingContext ForSignalling() => new(false, true, false, Loop);

    /* Code inside this code which never leaves. */
    internal WritingContext ForCodeNotLeaving() => new(false, false, false, Loop);
}
