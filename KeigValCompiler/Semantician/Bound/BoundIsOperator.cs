using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "value is T": whether the value is a T when the code runs, a bool, never a constant. As in C#, only what the value
 * already is counts, through a reference, boxing, unboxing or nullable conversion; a numeric, enum or user-defined
 * conversion takes no part, and null is never a T. */
internal sealed class BoundIsOperator : BoundExpression
{
    // Internal fields.
    internal BoundExpression Operand { get; private init; }
    internal SemanticType TestedType { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Operand };


    // Constructors.
    internal BoundIsOperator(Statement syntax, BoundExpression operand, SemanticType testedType, SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
        TestedType = testedType ?? throw new ArgumentNullException(nameof(testedType));
    }
}
