using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "left ?? right": the left value when it is not null, converted to the type of the whole (LeftConversion), which
 * for a Nullable taken from it is its value, and otherwise the right value, already converted, which is run only
 * then, and may be a throw expression. */
internal sealed class BoundNullCoalescing : BoundExpression
{
    // Internal fields.
    internal BoundExpression Left { get; private init; }
    internal BoundExpression Right { get; private init; }
    internal Conversion LeftConversion { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Left, Right };


    // Constructors.
    internal BoundNullCoalescing(Statement syntax,
        BoundExpression left,
        BoundExpression right,
        Conversion leftConversion,
        SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
        LeftConversion = leftConversion ?? throw new ArgumentNullException(nameof(leftConversion));
    }
}
