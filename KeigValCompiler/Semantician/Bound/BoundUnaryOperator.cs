using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* An operator on one value, written before it: "-x", "!x", "~x" or "+x". The operand is converted to what the
 * operator takes. The operator is one a type declares, the method, a builtin one of the library's among them, or one
 * the language gives every enum; it is lifted when it works on the Nullables of the value types it is between,
 * giving null for null. A constant when C# says it is one. */
internal sealed class BoundUnaryOperator : BoundExpression
{
    // Internal fields.
    internal StatementOperator Operator { get; private init; }
    internal BoundExpression Operand { get; private init; }
    internal OperatorSource Source { get; private init; }
    internal PackFunction? Method { get; private init; }
    internal bool IsLifted { get; private init; }

    /* What the operator does when its result does not fit its type, which it decides for "-" on integers. */
    internal OverflowContext OverflowContext { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Operand };


    // Constructors.
    internal BoundUnaryOperator(Statement syntax,
        StatementOperator unaryOperator,
        BoundExpression operand,
        OperatorSource source,
        PackFunction? method,
        bool isLifted,
        OverflowContext overflowContext,
        SemanticType type,
        ConstantValue? constantValue)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), constantValue)
    {
        Operator = unaryOperator;
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
        Source = source;
        Method = method;
        IsLifted = isLifted;
        OverflowContext = overflowContext;
    }
}
