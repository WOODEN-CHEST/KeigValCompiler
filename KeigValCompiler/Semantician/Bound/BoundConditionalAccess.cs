using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "receiver?.rest": null when the receiver is null, and otherwise the rest of the chain, run on the receiver, which
 * the rest names as a BoundConditionalReceiver, of the receiver's type, or its value type for a Nullable. Its type
 * is the rest's, or the Nullable of it when that is a value type which is not one. */
internal sealed class BoundConditionalAccess : BoundExpression
{
    // Internal fields.
    internal BoundExpression Receiver { get; private init; }
    internal BoundExpression WhenNotNull { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Receiver, WhenNotNull };


    // Constructors.
    internal BoundConditionalAccess(Statement syntax,
        BoundExpression receiver,
        BoundExpression whenNotNull,
        SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
        WhenNotNull = whenNotNull ?? throw new ArgumentNullException(nameof(whenNotNull));
    }
}
