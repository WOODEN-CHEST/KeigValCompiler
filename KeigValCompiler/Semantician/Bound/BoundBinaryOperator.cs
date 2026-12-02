using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* An operator between two values, "left op right", each converted to what the operator takes. The operator is one a
 * type declares, the method, a builtin one of the library's among them, or one the language gives: an enum's, a
 * delegate's, equality of references or of a Nullable with null, or "&&" and "||" on bool, which run the right
 * operand only when the left does not decide the answer. It is lifted when it works on the Nullables of the value
 * types it is between. A constant when C# says it is one. */
internal sealed class BoundBinaryOperator : BoundExpression
{
    // Internal fields.
    internal StatementOperator Operator { get; private init; }
    internal BoundExpression Left { get; private init; }
    internal BoundExpression Right { get; private init; }
    internal OperatorSource Source { get; private init; }
    internal PackFunction? Method { get; private init; }
    internal bool IsLifted { get; private init; }

    /* What the operator does when its result does not fit its type, which it decides for "+", "-", "*", "/" and "%"
     * on integers and enums. */
    internal OverflowContext OverflowContext { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Left, Right };


    // Constructors.
    internal BoundBinaryOperator(Statement syntax,
        StatementOperator binaryOperator,
        BoundExpression left,
        BoundExpression right,
        OperatorSource source,
        PackFunction? method,
        bool isLifted,
        OverflowContext overflowContext,
        SemanticType type,
        ConstantValue? constantValue)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), constantValue)
    {
        Operator = binaryOperator;
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
        Source = source;
        Method = method;
        IsLifted = isLifted;
        OverflowContext = overflowContext;
    }
}
