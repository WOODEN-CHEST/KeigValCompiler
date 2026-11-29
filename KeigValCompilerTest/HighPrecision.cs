using System.Numerics;

namespace KeigValCompilerTest;

/* Real numbers in BigInteger fixed point, to DIGITS decimal places, from which the decimal runtime's tables and
 * the results of its approximating functions are checked. Every value comes from exact integer operations and
 * series, never from Math or a double, whose last bit may differ between machines, and carries far more digits
 * than any check needs: a series here is off by a few units in its last place at most. Rounding refuses a value
 * too close to halfway to decide at that precision, rather than guess. */
internal static class HighPrecision
{
    // Static fields.
    /* The decimal places every value carries, and the guard digits a series works in on top of them. */
    internal const int DIGITS = 60;
    private const int GUARD_DIGITS = 10;

    /* atan's series is summed for arguments below 1 / ATAN_SERIES_LIMIT. */
    private const int ATAN_SERIES_LIMIT = 10;

    /* How close to halfway a value may come before rounding it is refused: 10^-UNDECIDABLE_DIGITS of the
     * unit it is rounded to, far beyond the error of any value here, and far closer than any value a check
     * rounds. */
    private const int UNDECIDABLE_DIGITS = 20;

    /* The largest magnitude Exp takes, past which its series would take more terms than any check needs. */
    private const int MAX_EXP_ARGUMENT = 10;

    /* The two series ln 10 is built from: ln 10 = 6 atanh(1/3) + 2 atanh(1/9), since 10 = 2^3 * 5/4. ln 2 is the
     * first of them alone: ln 2 = 2 atanh(1/3). */
    private const int LN_10_FIRST_BASE = 3;
    private const int LN_10_FIRST_FACTOR = 6;
    private const int LN_10_SECOND_BASE = 9;
    private const int LN_10_SECOND_FACTOR = 2;
    private const int LN_2_FACTOR = 2;

    /* Machin's formula: pi = 16 atan(1/5) - 4 atan(1/239). */
    private const int PI_FIRST_BASE = 5;
    private const int PI_FIRST_FACTOR = 16;
    private const int PI_SECOND_BASE = 239;
    private const int PI_SECOND_FACTOR = 4;

    /* The quarter turns of the four quadrants, by which a reduced sine and cosine are put back. */
    private const int QUADRANTS = 4;

    /* Binary32: a 24 bit significand with its leading bit implied, and the exponents of the normal floats. */
    private const int FLOAT_FRACTION_BITS = 23;
    private const int FLOAT_EXPONENT_BIAS = 127;
    private const int FLOAT_MIN_EXPONENT = -126;
    private const int FLOAT_MAX_EXPONENT = 127;
    private const int FLOAT_SIGN_BIT = 31;

    /* The smallest magnitude RoundToFloat takes, which keeps a value's error far below its float's last bit. */
    private const int MIN_FLOAT_DECIMAL_EXPONENT = -30;

    internal static readonly BigInteger ONE = BigInteger.Pow(10, DIGITS);

    private static readonly BigInteger GUARD = BigInteger.Pow(10, GUARD_DIGITS);
    private static readonly BigInteger WORKING_ONE = ONE * GUARD;
    private static readonly BigInteger LN_10_WORKING =
        (LN_10_FIRST_FACTOR * AtanhOfReciprocal(LN_10_FIRST_BASE))
        + (LN_10_SECOND_FACTOR * AtanhOfReciprocal(LN_10_SECOND_BASE));
    private static readonly BigInteger LN_2_WORKING = LN_2_FACTOR * AtanhOfReciprocal(LN_10_FIRST_BASE);
    private static readonly BigInteger PI_WORKING = (PI_FIRST_FACTOR * AtanOfReciprocal(PI_FIRST_BASE))
        - (PI_SECOND_FACTOR * AtanOfReciprocal(PI_SECOND_BASE));
    private static readonly BigInteger HALF_PI_WORKING = PI_WORKING / 2;
    private static readonly BigInteger UNDECIDABLE_SCALE = BigInteger.Pow(10, UNDECIDABLE_DIGITS);

    internal static readonly BigInteger LN_10 = FloorDivide(LN_10_WORKING, GUARD);
    internal static readonly BigInteger LN_2 = FloorDivide(LN_2_WORKING, GUARD);
    internal static readonly BigInteger PI = FloorDivide(PI_WORKING, GUARD);


    // Internal static methods.
    /* Values. */
    /* numerator / denominator, rounded towards negative infinity. */
    internal static BigInteger FromFraction(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(denominator), "A denominator has to be positive.");
        }
        return FloorDivide(numerator * ONE, denominator);
    }

    internal static BigInteger FromInteger(BigInteger value) => value * ONE;

    /* left * right, rounded towards negative infinity. */
    internal static BigInteger Multiply(BigInteger left, BigInteger right) => FloorDivide(left * right, ONE);

    /* Functions. */
    /* e^x for |x| up to MAX_EXP_ARGUMENT, by its Taylor series. */
    internal static BigInteger Exp(BigInteger x) => FloorDivide(ExpWorking(x * GUARD), GUARD);

    /* 10^x for |x| up to MAX_EXP_ARGUMENT / ln 10, as e^(x ln 10). */
    internal static BigInteger Pow10(BigInteger x) =>
        FloorDivide(ExpWorking(FloorDivide(x * LN_10_WORKING, ONE)), GUARD);

    /* ln x for any x above 0. Powers of ten move x into [1, 10) and powers of two then into [1/sqrt(2), sqrt(2)),
     * where ln z = 2 atanh((z - 1) / (z + 1)), whose ratio is below 0.18, so that each term of the series is
     * more than thirty times smaller than the one before. */
    internal static BigInteger Ln(BigInteger x)
    {
        if (x.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "A logarithm takes values above 0.");
        }
        BigInteger Working = x * GUARD;
        int Tens = Working.ToString().Length - WORKING_ONE.ToString().Length;
        Working = (Tens >= 0) ? (Working / BigInteger.Pow(10, Tens)) : (Working * BigInteger.Pow(10, -Tens));
        int Twos = 0;
        while ((Working * Working) >= (2 * WORKING_ONE * WORKING_ONE))
        {
            Working /= 2;
            Twos++;
        }

        BigInteger Ratio = (Working - WORKING_ONE) * WORKING_ONE / (Working + WORKING_ONE);
        BigInteger RatioSquared = Ratio * Ratio / WORKING_ONE;
        BigInteger Power = Ratio;
        BigInteger Sum = BigInteger.Zero;
        for (int Denominator = 1; !Power.IsZero; Denominator += 2)
        {
            Sum += Power / Denominator;
            Power = Power * RatioSquared / WORKING_ONE;
        }
        return FloorDivide((Tens * LN_10_WORKING) + (Twos * LN_2_WORKING) + (2 * Sum), GUARD);
    }

    /* sin x and cos x for any x, reduced by pi/2 in working precision, which for |x| up to 10^9 leaves more
     * than fifty places of the reduced angle, and then summed by their Taylor series. */
    internal static BigInteger Sin(BigInteger x) => FloorDivide(SinCosWorking(x * GUARD, false), GUARD);

    internal static BigInteger Cos(BigInteger x) => FloorDivide(SinCosWorking(x * GUARD, true), GUARD);

    /* atan x for any x, asin x and acos x for x from -1 to 1. Past 1, atan x is pi/2 - atan(1/x); up to it, the
     * angle is halved by atan x = 2 atan(x / (1 + sqrt(1 + x^2))) until x is below 0.1, after which its series
     * gains more than two digits a term. asin x is atan(x / sqrt(1 - x^2)), and acos x is pi/2 - asin x. */
    internal static BigInteger Atan(BigInteger x) => FloorDivide(AtanWorking(x * GUARD), GUARD);

    internal static BigInteger Asin(BigInteger x) => FloorDivide(AsinWorking(x * GUARD), GUARD);

    internal static BigInteger Acos(BigInteger x) =>
        FloorDivide(HALF_PI_WORKING - AsinWorking(x * GUARD), GUARD);

    /* Rounding. */
    /* The integer nearest to a value. */
    internal static BigInteger RoundToInteger(BigInteger value)
    {
        BigInteger Whole = FloorDivide(value, ONE);
        BigInteger FromHalf = (2 * (value - (Whole * ONE))) - ONE;
        if ((BigInteger.Abs(FromHalf) * UNDECIDABLE_SCALE) < ONE)
        {
            throw new InvalidOperationException(
                $"{value} * 10^-{DIGITS} is too close to halfway between two integers to round.");
        }
        return (FromHalf.Sign > 0) ? (Whole + 1) : Whole;
    }

    /* The float nearest to a value, ties going to the even one, for a value of 0 or of a magnitude from
     * 10^MIN_FLOAT_DECIMAL_EXPONENT to the largest float. The bits are put together by hand, so that no float
     * arithmetic rounds on the way. */
    internal static float RoundToFloat(BigInteger value)
    {
        if (value.IsZero)
        {
            return 0f;
        }
        BigInteger Magnitude = BigInteger.Abs(value);
        if ((Magnitude * BigInteger.Pow(10, -MIN_FLOAT_DECIMAL_EXPONENT)) < ONE)
        {
            throw new ArgumentOutOfRangeException(nameof(value),
                $"{value} * 10^-{DIGITS} is too small to round to a float with any certainty.");
        }

        /* The power of two at or below the magnitude, from the lengths of its numerator and denominator in
         * bits, which place it within one either way. */
        int Exponent = (int)(Magnitude.GetBitLength() - ONE.GetBitLength());
        while (!IsAtLeastPowerOfTwo(Magnitude, Exponent))
        {
            Exponent--;
        }
        while (IsAtLeastPowerOfTwo(Magnitude, Exponent + 1))
        {
            Exponent++;
        }

        /* The significand, Magnitude / 10^DIGITS * 2^(23 - Exponent), from 2^23 up to 2^24. */
        int Shift = FLOAT_FRACTION_BITS - Exponent;
        BigInteger Numerator = (Shift >= 0) ? (Magnitude << Shift) : Magnitude;
        BigInteger Denominator = (Shift >= 0) ? ONE : (ONE << -Shift);
        BigInteger Significand = BigInteger.DivRem(Numerator, Denominator, out BigInteger Rest);
        BigInteger FromHalf = (2 * Rest) - Denominator;
        if ((BigInteger.Abs(FromHalf) * UNDECIDABLE_SCALE) < Denominator)
        {
            throw new InvalidOperationException(
                $"{value} * 10^-{DIGITS} is too close to halfway between two floats to round.");
        }
        if ((FromHalf.Sign > 0) || ((FromHalf.Sign == 0) && !Significand.IsEven))
        {
            Significand++;
        }
        if (Significand == (BigInteger.One << (FLOAT_FRACTION_BITS + 1)))
        {
            Significand >>= 1;
            Exponent++;
        }
        if ((Exponent < FLOAT_MIN_EXPONENT) || (Exponent > FLOAT_MAX_EXPONENT))
        {
            throw new ArgumentOutOfRangeException(nameof(value),
                $"{value} * 10^-{DIGITS} is outside the normal floats.");
        }

        int Bits = ((Exponent + FLOAT_EXPONENT_BIAS) << FLOAT_FRACTION_BITS)
            | (int)(Significand - (BigInteger.One << FLOAT_FRACTION_BITS));
        if (value.Sign < 0)
        {
            Bits |= 1 << FLOAT_SIGN_BIT;
        }
        return BitConverter.Int32BitsToSingle(Bits);
    }

    /* A value as a double, for reporting how far apart two values are, never for deciding anything. */
    internal static double ToDouble(BigInteger value) => (double)value / (double)ONE;

    /* numerator / denominator, rounded towards negative infinity, which BigInteger's own division does not do
     * for a negative quotient. */
    internal static BigInteger FloorDivide(BigInteger numerator, BigInteger denominator)
    {
        BigInteger Quotient = BigInteger.DivRem(numerator, denominator, out BigInteger Rest);
        return ((Rest.Sign != 0) && ((Rest.Sign < 0) != (denominator.Sign < 0))) ? (Quotient - 1) : Quotient;
    }


    // Private static methods.
    /* atan x for x in working precision, as Atan describes. */
    private static BigInteger AtanWorking(BigInteger x)
    {
        if (x.Sign < 0)
        {
            return -AtanWorking(-x);
        }
        if (x > WORKING_ONE)
        {
            return HALF_PI_WORKING - AtanWorking(WORKING_ONE * WORKING_ONE / x);
        }
        int Halvings = 0;
        while ((x * ATAN_SERIES_LIMIT) > WORKING_ONE)
        {
            BigInteger Root = SquareRootWorking(WORKING_ONE + (x * x / WORKING_ONE));
            x = x * WORKING_ONE / (WORKING_ONE + Root);
            Halvings++;
        }
        BigInteger Square = x * x / WORKING_ONE;
        BigInteger Power = x;
        BigInteger Sum = BigInteger.Zero;
        for (int Denominator = 1; !Power.IsZero; Denominator += 2)
        {
            Sum += (((Denominator / 2) % 2) == 0) ? (Power / Denominator) : -(Power / Denominator);
            Power = Power * Square / WORKING_ONE;
        }
        return Sum << Halvings;
    }

    /* asin x for x from -1 to 1 in working precision. */
    private static BigInteger AsinWorking(BigInteger x)
    {
        if (BigInteger.Abs(x) >= WORKING_ONE)
        {
            return (x.Sign < 0) ? -HALF_PI_WORKING : HALF_PI_WORKING;
        }
        BigInteger Cosine = SquareRootWorking(WORKING_ONE - (x * x / WORKING_ONE));
        return AtanWorking(x * WORKING_ONE / Cosine);
    }

    /* The square root of a value above 0 in working precision, by Newton's method on integers. */
    private static BigInteger SquareRootWorking(BigInteger value)
    {
        BigInteger Scaled = value * WORKING_ONE;
        BigInteger Root = (BigInteger)Math.Sqrt((double)Scaled);
        while (true)
        {
            BigInteger Next = (Root + (Scaled / Root)) / 2;
            if (BigInteger.Abs(Next - Root) <= BigInteger.One)
            {
                while ((Next * Next) > Scaled)
                {
                    Next--;
                }
                while (((Next + 1) * (Next + 1)) <= Scaled)
                {
                    Next++;
                }
                return Next;
            }
            Root = Next;
        }
    }

    /* e^x for x and the result in working precision, DIGITS + GUARD_DIGITS places. */
    private static BigInteger ExpWorking(BigInteger x)
    {
        if (BigInteger.Abs(x) > (MAX_EXP_ARGUMENT * WORKING_ONE))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"Exp takes magnitudes up to {MAX_EXP_ARGUMENT}.");
        }
        BigInteger Term = WORKING_ONE;
        BigInteger Sum = WORKING_ONE;
        for (int Index = 1; !Term.IsZero; Index++)
        {
            Term = Term * x / (WORKING_ONE * Index);
            Sum += Term;
        }
        return Sum;
    }

    /* The sine, or the cosine, of x in working precision: x less the nearest whole number k of quarter turns,
     * which leaves r of at most pi/4, and then sin(x) = sin r, cos r, -sin r or -cos r for k mod 4 from 0 to 3,
     * cos(x) being sin(x + pi/2). */
    private static BigInteger SinCosWorking(BigInteger x, bool isCosine)
    {
        BigInteger Turns = FloorDivide((2 * x) + HALF_PI_WORKING, 2 * HALF_PI_WORKING);
        BigInteger Reduced = x - (Turns * HALF_PI_WORKING);
        int Quadrant = (int)(((Turns % QUADRANTS) + QUADRANTS + (isCosine ? 1 : 0)) % QUADRANTS);
        BigInteger Square = Reduced * Reduced / WORKING_ONE;
        BigInteger Value = BigInteger.Zero;
        /* sin r = r - r^3/3! + ..., or cos r = 1 - r^2/2! + ..., as Quadrant is even or odd. */
        BigInteger Term = ((Quadrant % 2) == 0) ? Reduced : WORKING_ONE;
        for (int Index = ((Quadrant % 2) == 0) ? 1 : 0; !Term.IsZero; Index += 2)
        {
            Value += Term;
            Term = -Term * Square / (WORKING_ONE * (Index + 1) * (Index + 2));
        }
        return (Quadrant < 2) ? Value : -Value;
    }

    /* atan(1 / q) = 1/q - 1/(3 q^3) + 1/(5 q^5) - ..., in working precision. */
    private static BigInteger AtanOfReciprocal(int q)
    {
        BigInteger Power = WORKING_ONE / q;
        BigInteger Sum = BigInteger.Zero;
        for (int Denominator = 1; !Power.IsZero; Denominator += 2)
        {
            Sum += (((Denominator / 2) % 2) == 0) ? (Power / Denominator) : -(Power / Denominator);
            Power /= q * q;
        }
        return Sum;
    }

    /* atanh(1 / q) = 1/q + 1/(3 q^3) + 1/(5 q^5) + ..., in working precision. */
    private static BigInteger AtanhOfReciprocal(int q)
    {
        BigInteger Power = WORKING_ONE / q;
        BigInteger Sum = BigInteger.Zero;
        for (int Denominator = 1; !Power.IsZero; Denominator += 2)
        {
            Sum += Power / Denominator;
            Power /= q * q;
        }
        return Sum;
    }

    /* Whether magnitude * 10^-DIGITS is at least 2^exponent. */
    private static bool IsAtLeastPowerOfTwo(BigInteger magnitude, int exponent)
    {
        return (exponent >= 0) ? (magnitude >= (ONE << exponent)) : ((magnitude << -exponent) >= ONE);
    }
}
