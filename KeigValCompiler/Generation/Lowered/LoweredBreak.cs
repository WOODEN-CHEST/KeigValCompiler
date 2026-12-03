using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* "break": ends the loop it names, the innermost around it, which goes on after the loop. */
internal sealed class LoweredBreak : LoweredStatement
{
    // Internal fields.
    internal LoweredLoopLabel Loop { get; private init; }
    internal override IEnumerable<Register> Reads => Array.Empty<Register>();
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();


    // Constructors.
    internal LoweredBreak(LoweredLoopLabel loop)
    {
        Loop = loop ?? throw new ArgumentNullException(nameof(loop));
    }
}
