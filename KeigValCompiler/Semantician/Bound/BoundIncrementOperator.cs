using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "++target", "target++", "--target" or "target--": the target read once, the operator run on it and its result
 * given back to it. Its value is the target's after the change when written before it, and before the change when
 * written after it. The operator is a builtin one of the library's, one an enum has, or a user-defined one, and may
 * be lifted. */
internal sealed class BoundIncrementOperator : BoundExpression
{
    // Internal fields.
    internal BoundExpression Target { get; private init; }
    internal bool IsIncrement { get; private init; }
    internal bool IsPrefix { get; private init; }
    internal OperatorSource Source { get; private init; }
    internal PackFunction? Method { get; private init; }
    internal bool IsLifted { get; private init; }

    /* What the operator does when its result does not fit the target's type, which it decides for integers, char
     * and enums. */
    internal OverflowContext OverflowContext { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Target };


    // Constructors.
    internal BoundIncrementOperator(Statement syntax,
        BoundExpression target,
        bool isIncrement,
        bool isPrefix,
        OperatorSource source,
        PackFunction? method,
        bool isLifted,
        OverflowContext overflowContext,
        SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        IsIncrement = isIncrement;
        IsPrefix = isPrefix;
        Source = source;
        Method = method;
        IsLifted = isLifted;
        OverflowContext = overflowContext;
    }
}
