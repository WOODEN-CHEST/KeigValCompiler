using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* "while", which runs its body for as long as its condition, converted to bool, is true, testing it before each
 * round. */
internal sealed class BoundWhile : BoundLoop
{
    // Internal fields.
    internal BoundExpression Condition { get; private init; }
    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Condition, Body };


    // Constructors.
    internal BoundWhile(Statement syntax, BoundExpression condition, BoundBlock body, LoopLabel label)
        : base(syntax, body, label)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
    }
}
