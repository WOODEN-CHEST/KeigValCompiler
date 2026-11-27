using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "value as T": the value as a T when it is one when the code runs, and null otherwise, its type being T. The
 * conversion is the one which takes the value to T when it is one: a reference, boxing, unboxing or nullable
 * conversion, the identity, or the literal null's. Between types which involve generic parameters, whose
 * instantiations decide it, there may be none written here. */
internal sealed class BoundAsOperator : BoundExpression
{
    // Internal fields.
    internal BoundExpression Operand { get; private init; }
    internal Conversion Conversion { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Operand };


    // Constructors.
    internal BoundAsOperator(Statement syntax, BoundExpression operand, Conversion conversion, SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
        Conversion = conversion ?? throw new ArgumentNullException(nameof(conversion));
    }
}
