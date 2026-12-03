using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* "continue": ends the round of the loop it names, the innermost around it, which goes on as the end of its body
 * does: a "for" runs its iterators, and the loop tests its condition for the next round. */
internal sealed class LoweredContinue : LoweredStatement
{
    // Internal fields.
    internal LoweredLoopLabel Loop { get; private init; }
    internal override IEnumerable<Register> Reads => Array.Empty<Register>();
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();


    // Constructors.
    internal LoweredContinue(LoweredLoopLabel loop)
    {
        Loop = loop ?? throw new ArgumentNullException(nameof(loop));
    }
}
