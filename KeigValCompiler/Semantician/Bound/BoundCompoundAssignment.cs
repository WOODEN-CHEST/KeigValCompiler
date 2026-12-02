using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "target op= value": the target, read and converted to what the operator takes (LeftConversion), the operator run
 * with the value, already converted, and its result converted back to the target's type (ResultConversion) and
 * given to it. As in C#, a builtin operator's result may be converted back explicitly, as "b += 1" for a byte does,
 * where the value converts to the target's type; any other's has to convert implicitly. The target is read once. */
internal sealed class BoundCompoundAssignment : BoundExpression
{
    // Internal fields.
    internal BoundExpression Target { get; private init; }
    internal BoundExpression Value { get; private init; }
    internal OverloadableOperator Operator { get; private init; }
    internal OperatorSource Source { get; private init; }
    internal PackFunction? Method { get; private init; }
    internal bool IsLifted { get; private init; }
    internal Conversion LeftConversion { get; private init; }
    internal Conversion ResultConversion { get; private init; }

    /* What the operator, and the result's conversion back, do when a result does not fit its type, which it decides
     * for "+", "-", "*", "/" and "%" on integers and enums, and for a conversion back to a smaller integer type. */
    internal OverflowContext OverflowContext { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Target, Value };


    // Constructors.
    internal BoundCompoundAssignment(Statement syntax,
        BoundExpression target,
        BoundExpression value,
        OverloadableOperator compoundOperator,
        OperatorSource source,
        PackFunction? method,
        bool isLifted,
        Conversion leftConversion,
        Conversion resultConversion,
        OverflowContext overflowContext,
        SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Value = value ?? throw new ArgumentNullException(nameof(value));
        Operator = compoundOperator;
        Source = source;
        Method = method;
        IsLifted = isLifted;
        LeftConversion = leftConversion ?? throw new ArgumentNullException(nameof(leftConversion));
        ResultConversion = resultConversion ?? throw new ArgumentNullException(nameof(resultConversion));
        OverflowContext = overflowContext;
    }
}
