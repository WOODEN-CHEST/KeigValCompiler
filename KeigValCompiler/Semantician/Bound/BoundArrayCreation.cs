using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* A new array holding the values given, in order, each converted to the element type: what a call passes to a
 * "params" parameter given its values one by one, which may be none. */
internal sealed class BoundArrayCreation : BoundExpression
{
    // Internal fields.
    internal SemanticType ElementType { get; private init; }
    internal IReadOnlyList<BoundExpression> Elements { get; private init; }

    internal override IEnumerable<BoundNode> Children => Elements;


    // Constructors.
    internal BoundArrayCreation(Statement syntax,
        SemanticType arrayType,
        SemanticType elementType,
        IReadOnlyList<BoundExpression> elements)
        : base(syntax, arrayType ?? throw new ArgumentNullException(nameof(arrayType)), null)
    {
        ElementType = elementType ?? throw new ArgumentNullException(nameof(elementType));
        Elements = elements ?? throw new ArgumentNullException(nameof(elements));
    }
}
