using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* "break", which leaves the innermost loop around it, going on after the loop. */
internal sealed class BoundBreak : BoundStatement
{
    // Internal fields.
    /* The loop it leaves. */
    internal LoopLabel Loop { get; private init; }
    internal override IEnumerable<BoundNode> Children => Array.Empty<BoundNode>();


    // Constructors.
    internal BoundBreak(Statement syntax, LoopLabel loop) : base(syntax)
    {
        Loop = loop ?? throw new ArgumentNullException(nameof(loop));
    }
}
