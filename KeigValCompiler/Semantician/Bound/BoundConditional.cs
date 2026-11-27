using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "condition ? whenTrue : whenFalse", only one of the two values run. Its type is the one the two values have in
 * common, each converted to it; with none, as C# allows since version 9, it takes the type it is converted to, each
 * value converted to that, and until then has no type of its own. A constant when all three are. */
internal sealed class BoundConditional : BoundExpression
{
    // Internal fields.
    internal BoundExpression Condition { get; private init; }
    internal BoundExpression WhenTrue { get; private init; }
    internal BoundExpression WhenFalse { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Condition, WhenTrue, WhenFalse };


    // Constructors.
    internal BoundConditional(Statement syntax,
        BoundExpression condition,
        BoundExpression whenTrue,
        BoundExpression whenFalse,
        SemanticType? type,
        ConstantValue? constantValue)
        : base(syntax, type, constantValue)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        WhenTrue = whenTrue ?? throw new ArgumentNullException(nameof(whenTrue));
        WhenFalse = whenFalse ?? throw new ArgumentNullException(nameof(whenFalse));
    }
}
