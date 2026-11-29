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

    /* An exact value within 10^-EXACT_PLACES of a unit of a nine digit decimal is taken to be that decimal: a
     * logarithm whose exact value has nine digits, such as log2(8) = 3, comes out of the fixed point a few
     * units of its last place away, and no other comes anywhere near that close. */
    private const int EXACT_PLACES = 30;

    private static readonly BigInteger MANTISSA_SCALE = TwoIntDecimal.MIN_MANTISSA;


    // Internal static methods.
    /* The cube root, of the sign of the value. With the exponent split into three times a third q and a rest r,
     * it is the root of the integer N = |m| * 10^(16 + r), whose lower neighbour is floor(cbrt(N)), at q. */
    internal static FaithfulRange Cbrt((int Mantissa, int Exponent) value)
    {
        if (ExactDecimal.IsNaN(value) || ExactDecimal.IsZero(value) || ExactDecimal.IsInfinity(value))
        {
            return Both(value);
        }
        int Third = (int)Math.Floor(value.Exponent / 3.0);
        int ExponentRest = value.Exponent - (3 * Third);
        BigInteger Radicand = Math.Abs(value.Mantissa)
            * BigInteger.Pow(10, (2 * MANTISSA_EXPONENT) + ExponentRest);
        BigInteger Below = GetFloorCubeRoot(Radicand);
        BigInteger Closeness = BigInteger.Pow(10, EXACT_PLACES);
        BigInteger Fraction = GetFloorCubeRoot(Radicand * BigInteger.Pow(Closeness, 3)) - (Below * Closeness);

        int Sign = Math.Sign(value.Mantissa);
        (int, int) Lower = Signed(Saturate(Below, Third), Sign);
        bool IsCube = (Below * Below * Below) == Radicand;
        (int, int) Upper = IsCube ? Lower : Signed(Saturate(Below + 1, Third), Sign);
        return new(Lower, Upper, IsCube ? 0 : ((double)Fraction / (double)Closeness));
    }

    /* 10^power. */
    internal static FaithfulRange Exp10((int Mantissa, int Exponent) power) => PowerOfTen(power, false);

    /* e^power. */
    internal static FaithfulRange Exp((int Mantissa, int Exponent) power) => PowerOfTen(power, true);

    /* log10(value), ln(value) and log2(value). */
    internal static FaithfulRange Log10((int Mantissa, int Exponent) value) =>
        Logarithm(value, HighPrecision.LN_10);

    internal static FaithfulRange Log((int Mantissa, int Exponent) value) =>
        Logarithm(value, HighPrecision.ONE);

    internal static FaithfulRange Log2((int Mantissa, int Exponent) value) =>
        Logarithm(value, HighPrecision.LN_2);

    /* log_base(value), ln(value) / ln(base), whose special values are what Divide gives the two logarithms. */
    internal static FaithfulRange LogWithBase((int Mantissa, int Exponent) value,
        (int Mantissa, int Exponent) numberBase)
    {
        (int Mantissa, int Exponent)? SpecialValue = GetSpecialLogarithm(value);
        (int Mantissa, int Exponent)? SpecialBase = GetSpecialLogarithm(numberBase);
        if ((SpecialValue != null) || (SpecialBase != null))
        {
            return Both(ExactDecimal.Divide(SpecialValue ?? GetSignOfLogarithm(value),
                SpecialBase ?? GetSignOfLogarithm(numberBase)));
        }
        BigInteger ValueLogarithm = GetNaturalLogarithm(value);
        BigInteger BaseLogarithm = GetNaturalLogarithm(numberBase);
        return Around(HighPrecision.FromFraction((BaseLogarithm.Sign < 0) ? -ValueLogarithm : ValueLogarithm,
            BigInteger.Abs(BaseLogarithm)));
    }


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

    /* The logarithm of a value in the base whose natural logarithm is given. NaN and the negative values give
     * NaN, zero gives -Infinity and Infinity gives Infinity. */
    private static FaithfulRange Logarithm((int Mantissa, int Exponent) value, BigInteger baseLogarithm)
    {
        if (ExactDecimal.IsNaN(value) || ExactDecimal.IsNegative(value))
        {
            return Both(ExactDecimal.NAN);
        }
        if (ExactDecimal.IsZero(value))
        {
            return Both(ExactDecimal.Infinity(true));
        }
        if (ExactDecimal.IsInfinity(value))
        {
            return Both(ExactDecimal.Infinity(false));
        }

        return Around(HighPrecision.FromFraction(GetNaturalLogarithm(value), baseLogarithm));
    }

    /* ln of a value above 0. */
    private static BigInteger GetNaturalLogarithm((int Mantissa, int Exponent) value)
    {
        BigInteger Mantissa = value.Mantissa * BigInteger.Pow(10, HighPrecision.DIGITS - MANTISSA_EXPONENT);
        return HighPrecision.Ln(Mantissa) + (value.Exponent * HighPrecision.LN_10);
    }

    /* A logarithm's special value, NaN for NaN or a negative value, -Infinity for zero, Infinity for Infinity
     * and 0 for 1, or null for any other value. */
    private static (int Mantissa, int Exponent)? GetSpecialLogarithm((int Mantissa, int Exponent) value)
    {
        if (ExactDecimal.IsNaN(value) || ExactDecimal.IsNegative(value))
        {
            return ExactDecimal.NAN;
        }
        if (ExactDecimal.IsZero(value) || ExactDecimal.IsInfinity(value))
        {
            return ExactDecimal.Infinity(ExactDecimal.IsZero(value));
        }
        return (value == (TwoIntDecimal.MIN_MANTISSA, 0)) ? ExactDecimal.ZERO : null;
    }

    /* A finite value of the same sign as the logarithm of a value above 0 and other than 1. */
    private static (int Mantissa, int Exponent) GetSignOfLogarithm((int Mantissa, int Exponent) value) =>
        ((value.Exponent < 0) ? -TwoIntDecimal.MIN_MANTISSA : TwoIntDecimal.MIN_MANTISSA, 0);

    /* The two nine digit decimals either side of an exact value, by magnitude, Lower being the one nearer zero,
     * or the one where the exact value is one. */
    private static FaithfulRange Around(BigInteger exact)
    {
        BigInteger Magnitude = BigInteger.Abs(exact);
        if (Magnitude < BigInteger.Pow(10, HighPrecision.DIGITS - EXACT_PLACES))
        {
            return Both(ExactDecimal.ZERO);
        }

        /* Magnitude has Digits digits, so the exact value lies in [10^(Digits - 61), 10^(Digits - 60)). */
        int Digits = Magnitude.ToString().Length;
        int Exponent = Digits - HighPrecision.DIGITS - 1;
        BigInteger Unit = BigInteger.Pow(10, Digits - DIGIT_COUNT);
        BigInteger Below = BigInteger.DivRem(Magnitude, Unit, out BigInteger Rest);
        BigInteger Closeness = BigInteger.Pow(10, EXACT_PLACES);
        if ((Unit - Rest) * Closeness < Unit)
        {
            Below++;
            Rest = BigInteger.Zero;
        }
        else if (Rest * Closeness < Unit)
        {
            Rest = BigInteger.Zero;
        }

        int Sign = exact.Sign;
        (int, int) Lower = Signed(Saturate(Below, Exponent), Sign);
        (int, int) Upper = Rest.IsZero ? Lower : Signed(Saturate(Below + 1, Exponent), Sign);
        return new(Lower, Upper, Rest.IsZero ? 0 : ((double)Rest / (double)Unit));
    }

    /* floor(cbrt(value)) for a value of 0 or more, by Newton's method in integers from above, which falls
     * until it reaches the root. */
    private static BigInteger GetFloorCubeRoot(BigInteger value)
    {
        if (value.IsZero)
        {
            return BigInteger.Zero;
        }
        BigInteger Root = BigInteger.One << (int)((value.GetBitLength() + 2) / 3);
        while (true)
        {
            BigInteger Next = ((2 * Root) + (value / (Root * Root))) / 3;
            if (Next >= Root)
            {
                return Root;
            }
            Root = Next;
        }
    }

    private static (int Mantissa, int Exponent) Signed((int Mantissa, int Exponent) value, int sign) =>
        (sign * value.Mantissa, value.Exponent);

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
