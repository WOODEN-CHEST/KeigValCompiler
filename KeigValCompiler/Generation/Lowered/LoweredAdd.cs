using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Adds a constant to a register, which reads it and gives it the sum, wrapping around as 32-bit ints do; a
 * negative amount removes its size. The amount is never int.MinValue, whose size no int holds, so that adding it
 * is an operation with a register holding it instead. */
internal sealed class LoweredAdd : LoweredStatement
{
    // Internal fields.
    internal Register Target { get; private init; }
    internal int Amount { get; private init; }
    internal override IEnumerable<Register> Reads => new[] { Target };
    internal override IEnumerable<Register> Writes => new[] { Target };


    // Constructors.
    internal LoweredAdd(Register target, int amount)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        if (amount == int.MinValue)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount,
                "int.MinValue is added with an operation, as no int holds its size.");
        }
        Amount = amount;
    }
}
