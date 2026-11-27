using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* A constant of an enum, named: a constant of the enum's type, its value worked out. Within an enum constant's
 * value, any enum's constant is an int instead, the type of an enum's values, as in C#. */
internal sealed class BoundEnumConstant : BoundExpression
{
    // Internal fields.
    internal PackEnumerationConstant Constant { get; private init; }

    internal override IEnumerable<BoundNode> Children => Array.Empty<BoundNode>();


    // Constructors.
    internal BoundEnumConstant(Statement syntax,
        PackEnumerationConstant constant,
        SemanticType type,
        ConstantValue value)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)),
            value ?? throw new ArgumentNullException(nameof(value)))
    {
        Constant = constant ?? throw new ArgumentNullException(nameof(constant));
    }
}
