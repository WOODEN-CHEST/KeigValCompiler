using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* A loop as the "break" and "continue" statements in its body name it, which the loop's node shares with theirs.
 * It is made when binding reaches the loop, before its body is bound, so that a jump in the body can name the loop
 * whose node does not exist yet. */
internal sealed class LoopLabel
{
    // Internal fields.
    /* The loop's statement, for the line messages about the loop point at. */
    internal Statement Loop { get; private init; }


    // Constructors.
    internal LoopLabel(Statement loop)
    {
        Loop = loop ?? throw new ArgumentNullException(nameof(loop));
    }
}
