using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* A decimal as a program reads it: its mantissa and its exponent as int providers, which are register reads, or
 * constants, so that the backend can write a constant operand inline, as in x * 2, with no register for it. An
 * operand is any value TwoIntDecimal can hold: a normalised finite value, zero as (0, 0), an infinity as
 * (+-999999999, int.MaxValue), or NaN as (1000000000, 0). Every decimal program runs on all of them without a
 * failing command. */
internal sealed class DecimalOperand
{
    // Internal fields.
    internal IntProvider Mantissa { get; private init; }
    internal IntProvider Exponent { get; private init; }


    // Constructors.
    internal DecimalOperand(IntProvider mantissa, IntProvider exponent)
    {
        Mantissa = mantissa ?? throw new ArgumentNullException(nameof(mantissa));
        Exponent = exponent ?? throw new ArgumentNullException(nameof(exponent));
    }
}
