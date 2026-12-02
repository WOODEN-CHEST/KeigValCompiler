using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* "continue", which ends the current round of the innermost loop around it and starts the next: a "while" or a
 * "do" tests its condition again, and a "for" runs its last part first. */
internal sealed class BoundContinue : BoundStatement
{
    // Internal fields.
    /* The loop whose next round it starts. */
    internal LoopLabel Loop { get; private init; }
    internal override IEnumerable<BoundNode> Children => Array.Empty<BoundNode>();


    // Constructors.
    internal BoundContinue(Statement syntax, LoopLabel loop) : base(syntax)
    {
        Loop = loop ?? throw new ArgumentNullException(nameof(loop));
    }
}
