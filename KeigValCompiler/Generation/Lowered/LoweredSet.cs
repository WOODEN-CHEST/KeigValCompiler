using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Sets a register to a constant. */
internal sealed class LoweredSet : LoweredStatement
{
    // Internal fields.
    internal Register Target { get; private init; }
    internal int Value { get; private init; }


    // Constructors.
    internal LoweredSet(Register target, int value)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Value = value;
    }
}
