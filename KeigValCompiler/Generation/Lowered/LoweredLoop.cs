using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* A loop, which runs round after round: "while" and "for" test their condition before each round, and "do" after
 * it. A round runs the condition block, which works the condition out, and tests the condition, then runs the body
 * and the iterators, a "for"'s last part, or for a "do", the body first. The condition holding starts the next
 * round, and its failing ends the loop, as a "break" in the body does; a "continue" in the body goes on as the end
 * of the body does. A condition known when compiling is no test: a loop whose condition is always true runs until
 * it is left, and a "do" whose condition is always false runs its body once. A "for"'s first part is lowered
 * before the loop, as statements of their own. The loop tests the registers its condition reads, and its blocks
 * name what they do themselves. */
internal sealed class LoweredLoop : LoweredStatement
{
    // Internal fields.
    /* What the "break" and "continue" statements leaving the loop or starting its next round name it by. */
    internal LoweredLoopLabel Label { get; private init; }

    /* Whether the condition is tested before each round, as in "while" and "for", rather than after it. */
    internal bool IsTestedFirst { get; private init; }

    internal LoweredBlock ConditionBlock { get; private init; }

    /* The condition, or null for one known when compiling. */
    internal LoweredCondition? Condition { get; private init; }

    /* When there is no condition to test, whether the loop goes on until it is left, rather than running once. */
    internal bool IsEndless { get; private init; }

    internal LoweredBlock Body { get; private init; }
    internal LoweredBlock Iterators { get; private init; }

    internal override IEnumerable<Register> Reads => Condition?.Reads ?? Array.Empty<Register>();
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();
    internal override IEnumerable<LoweredBlock> Blocks => new[] { ConditionBlock, Body, Iterators };


    // Constructors.
    /* A loop testing a condition which the condition block works out. */
    internal LoweredLoop(LoweredLoopLabel label,
        bool isTestedFirst,
        LoweredBlock conditionBlock,
        LoweredCondition condition,
        LoweredBlock body,
        LoweredBlock iterators)
        : this(label, isTestedFirst, conditionBlock, condition, false, body, iterators)
    {
        ArgumentNullException.ThrowIfNull(condition, nameof(condition));
    }

    /* A loop whose condition is known when compiling, though the condition block still runs each round for what it
     * does: always true, when the loop is endless, or always false, for a "do", which then runs its body once. */
    internal LoweredLoop(LoweredLoopLabel label,
        bool isTestedFirst,
        LoweredBlock conditionBlock,
        bool isEndless,
        LoweredBlock body,
        LoweredBlock iterators)
        : this(label, isTestedFirst, conditionBlock, null, isEndless, body, iterators)
    {
        if (isTestedFirst && !isEndless)
        {
            throw new ArgumentException("A loop testing its condition first, whose condition is always false, never "
                + "runs its body, and is no loop.", nameof(isEndless));
        }
    }

    private LoweredLoop(LoweredLoopLabel label,
        bool isTestedFirst,
        LoweredBlock conditionBlock,
        LoweredCondition? condition,
        bool isEndless,
        LoweredBlock body,
        LoweredBlock iterators)
    {
        Label = label ?? throw new ArgumentNullException(nameof(label));
        IsTestedFirst = isTestedFirst;
        ConditionBlock = conditionBlock ?? throw new ArgumentNullException(nameof(conditionBlock));
        Condition = condition;
        IsEndless = isEndless;
        Body = body ?? throw new ArgumentNullException(nameof(body));
        Iterators = iterators ?? throw new ArgumentNullException(nameof(iterators));
    }
}
