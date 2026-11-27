using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* "target ??= value": the target read once, and given the value, already converted, only when it is null; the whole
 * is the target's value when it was not null, and the value given otherwise, of the target's type, or for a Nullable
 * target, of its value type when the value converts to that. */
internal sealed class BoundNullCoalescingAssignment : BoundExpression
{
    // Internal fields.
    internal BoundExpression Target { get; private init; }
    internal BoundExpression Value { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Target, Value };


    // Constructors.
    internal BoundNullCoalescingAssignment(Statement syntax,
        BoundExpression target,
        BoundExpression value,
        SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}
