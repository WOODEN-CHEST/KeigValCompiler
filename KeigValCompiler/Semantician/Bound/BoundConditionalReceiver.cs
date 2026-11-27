using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* What the rest of a "?." chain runs on: the receiver of the BoundConditionalAccess around it, already found not to
 * be null, and run only once, as its value type when it is a Nullable. */
internal sealed class BoundConditionalReceiver : BoundExpression
{
    // Internal fields.
    internal override IEnumerable<BoundNode> Children => Array.Empty<BoundNode>();


    // Constructors.
    internal BoundConditionalReceiver(Statement syntax, SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null) { }
}
