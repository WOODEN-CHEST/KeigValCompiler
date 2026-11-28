using System.Numerics;
using KeigValCompiler.Semantician;

namespace KeigValCompilerTest;

/* What each approximating function may give, worked out apart from TwoIntDecimal with HighPrecision: one of the
 * two nine digit decimals either side of its exact value, which are one and the same where the exact value is
 * one, and the special values as TwoIntDecimal documents them, along with where the exact value lies between
 * the two. Values are their components, (mantissa, exponent), as in ExactDecimal. */
internal static class FaithfulDecimal
{
    // Static fields.
    private const int MANTISSA_EXPONENT = TwoIntDecimal.MANTISSA_EXPONENT;
    private const int DIGIT_COUNT = TwoIntDecimal.MANTISSA_DIGIT_COUNT;

    /* Below this exponent a power is held as the smallest fixed point magnitude of its sign, which changes
     * neither neighbour of ten or e raised to it. */
    private const int TINY_EXPONENT = MANTISSA_EXPONENT - HighPrecision.DIGITS + DIGIT_COUNT;

    private static readonly BigInteger MANTISSA_SCALE = TwoIntDecimal.MIN_MANTISSA;


    // Internal static methods.
    /* 10^power. */
    internal static FaithfulRange Exp10((int Mantissa, int Exponent) power) => PowerOfTen(power, false);

    /* e^power. */
    internal static FaithfulRange Exp((int Mantissa, int Exponent) power) => PowerOfTen(power, true);


    // Private static methods.
    /* Ten raised to the power, or to the power over ln 10. Past an exponent of nine for ten, or ten for e, the
     * magnitude is at least 10^9 and the result saturates. */
    private static FaithfulRange PowerOfTen((int Mantissa, int Exponent) power, bool isNatural)
    {
        if (ExactDecimal.IsNaN(power))
        {
            return Both(ExactDecimal.NAN);
        }
        if (ExactDecimal.IsZero(power))
        {
            return Both((TwoIntDecimal.MIN_MANTISSA, 0));
        }
        int SaturatingExponent = isNatural ? (DIGIT_COUNT + 1) : DIGIT_COUNT;
        if (ExactDecimal.IsInfinity(power) || (power.Exponent >= SaturatingExponent))
        {
            return Both(ExactDecimal.IsNegative(power) ? ExactDecimal.ZERO : ExactDecimal.Infinity(false));
        }

        BigInteger Power = (power.Exponent < TINY_EXPONENT) ? Math.Sign(power.Mantissa)
            : power.Mantissa * BigInteger.Pow(10, HighPrecision.DIGITS + power.Exponent - MANTISSA_EXPONENT);
        if (isNatural)
        {
            Power = HighPrecision.FromFraction(Power, HighPrecision.LN_10);
        }
        BigInteger Whole = HighPrecision.FloorDivide(Power, HighPrecision.ONE);
        BigInteger Mantissa = HighPrecision.Pow10(Power - HighPrecision.FromInteger(Whole)) * MANTISSA_SCALE;

        /* Where both neighbours saturate alike, the distance between them means nothing. */
        BigInteger Below = HighPrecision.FloorDivide(Mantissa, HighPrecision.ONE);
        BigInteger Distance = Mantissa - HighPrecision.FromInteger(Below);
        (int, int) Lower = Saturate(Below, Whole);
        (int, int) Upper = Distance.IsZero ? Lower : Saturate(Below + 1, Whole);
        return new(Lower, Upper, (Lower == Upper) ? 0 : HighPrecision.ToDouble(Distance));
    }

    /* A mantissa of nine digits, or 10^9 for a carry into the next decade, at an exponent which may lie outside
     * the usable range, saturated as the format saturates. */
    private static (int Mantissa, int Exponent) Saturate(BigInteger mantissa, BigInteger exponent)
    {
        if (mantissa == TwoIntDecimal.MANTISSA_LIMIT)
        {
            mantissa = TwoIntDecimal.MIN_MANTISSA;
            exponent++;
        }
        if (exponent > TwoIntDecimal.MAX_EXPONENT)
        {
            return ExactDecimal.Infinity(false);
        }
        if (exponent < TwoIntDecimal.MIN_EXPONENT)
        {
            return ExactDecimal.ZERO;
        }
        return ((int)mantissa, (int)exponent);
    }

    private static FaithfulRange Both((int Mantissa, int Exponent) value) => new(value, value, 0);
}
