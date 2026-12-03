using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Generation;

/* Whether the end of a function's bound body can be reached, as C# works out the reachability of statements and
 * their end points: nothing after a statement whose end cannot be reached can be; "return", "break" and "continue"
 * never reach their end; an "if" reaches its end when a branch it can take does, a condition with the constant
 * value true or false taking one branch only, or when it has no "else" and its condition is not the constant true;
 * a "while" or a "for" reaches its end when its condition is not the constant true, a "for" with none being always
 * true, or when a "break" in its body which can be reached leaves it; a "do" when such a "break" leaves it, or when
 * its condition, reached at the end of its body or by a "continue", is not the constant true. Only the constants
 * C# folds count, so that "x < int.MinValue" is not one, whatever the compiler makes of it later. Of the
 * statements the compiler does not turn into commands, "throw" never reaches its end and "foreach" always does;
 * whether a "switch" or a "try" does is not worked out, and code holding one is taken not to reach its end, so
 * that it is reported for that statement alone. */
internal static class EndReachability
{
    // Internal static methods.
    internal static bool CanReachEnd(BoundBlock body)
    {
        ArgumentNullException.ThrowIfNull(body, nameof(body));
        return CanReachEnd(body, new(ReferenceEqualityComparer.Instance), new(ReferenceEqualityComparer.Instance));
    }


    // Private static methods.
    /* Whether a statement, which can be reached, can reach its end, recording the loops which a "break" or a
     * "continue" in it which can be reached leaves or goes on with. */
    private static bool CanReachEnd(BoundStatement statement,
        HashSet<LoopLabel> broken,
        HashSet<LoopLabel> continued)
    {
        switch (statement)
        {
            case BoundBlock Block:
                return Block.Statements.All(inner => CanReachEnd(inner, broken, continued));

            case BoundReturn:
                return false;

            case BoundBreak Break:
                broken.Add(Break.Loop);
                return false;

            case BoundContinue Continue:
                continued.Add(Continue.Loop);
                return false;

            case BoundIf If:
                bool? IfCondition = GetConstant(If.Condition);
                bool IsThenEnd = (IfCondition != false) && CanReachEnd(If.Body, broken, continued);
                bool IsElseEnd = (IfCondition != true)
                    && ((If.ElseBody == null) || CanReachEnd(If.ElseBody, broken, continued));
                return IsThenEnd || IsElseEnd;

            case BoundWhile While:
                return CanReachEnd(While.Label, GetConstant(While.Condition), While.Body, broken, continued);

            case BoundFor For:
                bool? ForCondition = (For.Condition == null) ? true : GetConstant(For.Condition);
                return CanReachEnd(For.Label, ForCondition, For.Body, broken, continued);

            case BoundDoWhile Do:
                bool IsBodyEnd = CanReachEnd(Do.Body, broken, continued);
                return broken.Contains(Do.Label) || ((IsBodyEnd || continued.Contains(Do.Label))
                    && (GetConstant(Do.Condition) != true));

            case BoundNotYetSupportedStatement NotYet:
                return NotYet.Syntax is ForEachStatement;

            default:
                return true;
        }
    }

    /* Whether a loop testing its condition first reaches its end: its body is reached when the condition is not
     * the constant false. */
    private static bool CanReachEnd(LoopLabel label,
        bool? condition,
        BoundBlock body,
        HashSet<LoopLabel> broken,
        HashSet<LoopLabel> continued)
    {
        if (condition != false)
        {
            CanReachEnd(body, broken, continued);
        }
        return (condition != true) || broken.Contains(label);
    }

    /* A condition's constant value, as C# folds it, or null for one which is no constant. */
    private static bool? GetConstant(BoundExpression condition)
    {
        ConstantValue? Constant = condition.ConstantValue;
        return (Constant?.Kind == ConstantValueKind.Boolean) ? Constant.Boolean : null;
    }
}
