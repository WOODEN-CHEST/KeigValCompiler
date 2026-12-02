using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* "do ... while", which runs its body, then again for as long as its condition, converted to bool, is true,
 * testing it after each round. The condition sees none of the body's locals. */
internal sealed class BoundDoWhile : BoundLoop
{
    // Internal fields.
    internal BoundExpression Condition { get; private init; }
    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Body, Condition };


    // Constructors.
    internal BoundDoWhile(Statement syntax, BoundBlock body, BoundExpression condition, LoopLabel label)
        : base(syntax, body, label)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
    }
}
