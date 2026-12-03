using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* How the paths through a block or a statement of the intermediate form end, which picks the form each branch and
 * loop is written in: whether it returns from the function on no path, on some or on every one, and whether it can
 * break or continue the loop around it. A block's paths end as its statements' do, until one of them cannot reach
 * its end, after which nothing runs. An "if" ends as its branches do, an empty else block reaching its end. A loop
 * returns when its body can, and reaches its end when its condition can stop it, or a "break" in its body can;
 * the "break" and "continue" in a loop's body are the loop's own, as each names the innermost loop around it. A
 * "do" tests its condition only when its body can reach its end or continue, and one whose condition is always
 * false then ends. */
internal static class PathAnalysis
{
    // Internal static methods.
    internal static PathEnds GetEnds(LoweredBlock block)
    {
        ArgumentNullException.ThrowIfNull(block, nameof(block));
        PathEnds Ends = PathEnds.None;
        foreach (LoweredStatement Statement in block.Statements)
        {
            PathEnds StatementEnds = GetEnds(Statement);
            Ends |= StatementEnds & ~PathEnds.End;
            if (!StatementEnds.HasFlag(PathEnds.End))
            {
                return Ends;
            }
        }
        return Ends | PathEnds.End;
    }

    internal static PathEnds GetEnds(LoweredStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement, nameof(statement));
        switch (statement)
        {
            case LoweredReturn:
                return PathEnds.Return;

            case LoweredBreak:
                return PathEnds.Break;

            case LoweredContinue:
                return PathEnds.Continue;

            case LoweredIf If:
                return GetEnds(If.Then) | GetEnds(If.Else);

            case LoweredLoop Loop:
                PathEnds Body = GetEnds(Loop.Body);
                PathEnds Ends = Body & PathEnds.Return;
                bool IsConditionReached = Loop.IsTestedFirst
                    || ((Body & (PathEnds.End | PathEnds.Continue)) != PathEnds.None);
                bool CanConditionStop = (Loop.Condition != null) || !Loop.IsEndless;
                if (Body.HasFlag(PathEnds.Break) || (IsConditionReached && CanConditionStop))
                {
                    Ends |= PathEnds.End;
                }
                return Ends;

            default:
                return PathEnds.End;
        }
    }

    /* Whether a path through a statement reaches its end, so that the code after it runs. */
    internal static bool CanReachEnd(LoweredStatement statement)
    {
        return GetEnds(statement).HasFlag(PathEnds.End);
    }

    internal static bool CanReachEnd(LoweredBlock block)
    {
        return GetEnds(block).HasFlag(PathEnds.End);
    }
}
