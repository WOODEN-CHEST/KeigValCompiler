using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* A loop, "while", "do" or "for", whose body runs round after round. A "break" in the body leaves the loop, and a
 * "continue" starts its next round, each naming the loop by its label. */
internal abstract class BoundLoop : BoundStatement
{
    // Internal fields.
    internal BoundBlock Body { get; private init; }

    /* What the "break" and "continue" statements which leave the loop or start its next round name it by. */
    internal LoopLabel Label { get; private init; }


    // Constructors.
    internal BoundLoop(Statement syntax, BoundBlock body, LoopLabel label) : base(syntax)
    {
        Body = body ?? throw new ArgumentNullException(nameof(body));
        Label = label ?? throw new ArgumentNullException(nameof(label));
    }
}
