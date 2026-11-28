using System.Numerics;
using KeigValCompiler.Datapack.DecimalRuntime;
using KeigValCompiler.Semantician;

namespace KeigValCompilerTest;

/* What each decimal operation has to give, worked out apart from TwoIntDecimal and its programs: exactly, with
 * BigInteger, then rounded once to nine digits half away from zero where the operation rounds, and with the
 * special values as TwoIntDecimal documents them. Values are their components, (mantissa, exponent), which name
 * a value exactly, unlike its text, and no TwoIntDecimal operation is used to read them. */
internal static class ExactDecimal
{
    // Static fields.
    internal const int MAX_MANTISSA = TwoIntDecimal.MAX_MANTISSA;
    internal const int MIN_MANTISSA = TwoIntDecimal.MIN_MANTISSA;
    internal const int MAX_EXPONENT = TwoIntDecimal.MAX_EXPONENT;
    internal const int MIN_EXPONENT = TwoIntDecimal.MIN_EXPONENT;
    internal const int INFINITY_EXPONENT = TwoIntDecimal.INFINITY_EXPONENT;

    internal static readonly (int Mantissa, int Exponent) NAN = (TwoIntDecimal.MANTISSA_LIMIT, 0);
    internal static readonly (int Mantissa, int Exponent) ZERO = (0, 0);

    /* Digits past the ninth a quotient is worked out to, which is more than rounding it needs. */
    private const int QUOTIENT_EXTRA_DIGITS = 20;

    /* Exponents further apart than this leave the smaller operand of a sum no effect at all. */
    private const int SUM_EXPONENT_SPREAD = 40;

    private const int MANTISSA_EXPONENT = TwoIntDecimal.MANTISSA_EXPONENT;
    private const int DIGIT_COUNT = TwoIntDecimal.MANTISSA_DIGIT_COUNT;


    // Internal static methods.
    /* Classification, read off the components. */
    internal static bool IsNaN((int Mantissa, int Exponent) value) =>
        (value.Mantissa > MAX_MANTISSA) || (value.Mantissa < -MAX_MANTISSA);

    internal static bool IsInfinity((int Mantissa, int Exponent) value) =>
        !IsNaN(value) && (value.Exponent == INFINITY_EXPONENT);

    internal static bool IsZero((int Mantissa, int Exponent) value) => value.Mantissa == 0;

    internal static bool IsFinite((int Mantissa, int Exponent) value) => !IsNaN(value) && !IsInfinity(value);

    internal static bool IsNegative((int Mantissa, int Exponent) value) => value.Mantissa < 0;

    internal static (int Mantissa, int Exponent) Infinity(bool isNegative) =>
        (isNegative ? -MAX_MANTISSA : MAX_MANTISSA, INFINITY_EXPONENT);

    /* value * 10^unitExponent, rounded to nine digits half away from zero, an exponent past the usable range
     * saturating to an infinity or to zero, as FromComponents does. */
    internal static (int Mantissa, int Exponent) RoundToNineDigits(BigInteger value, long unitExponent)
    {
        if (value.IsZero)
        {
            return ZERO;
        }
        BigInteger Magnitude = BigInteger.Abs(value);
        int Digits = Magnitude.ToString().Length;
        BigInteger Kept;
        if (Digits <= DIGIT_COUNT)
        {
            Kept = Magnitude * BigInteger.Pow(10, DIGIT_COUNT - Digits);
        }
        else
        {
            BigInteger Scale = BigInteger.Pow(10, Digits - DIGIT_COUNT);
            Kept = BigInteger.DivRem(Magnitude, Scale, out BigInteger Dropped);
            if ((Dropped * 2) >= Scale)
            {
                Kept++;
            }
        }

        long Exponent = Digits - 1 + unitExponent;
        if (Kept == TwoIntDecimal.MANTISSA_LIMIT)
        {
            Kept = MIN_MANTISSA;
            Exponent++;
        }
        if (Exponent > MAX_EXPONENT)
        {
            return Infinity(value.Sign < 0);
        }
        if (Exponent < MIN_EXPONENT)
        {
            return ZERO;
        }
        return ((value.Sign < 0) ? -(int)Kept : (int)Kept, (int)Exponent);
    }

    /* Conversions. */
    internal static (int Mantissa, int Exponent) Normalize(int mantissa, int exponent) =>
        RoundToNineDigits(mantissa, (long)exponent - MANTISSA_EXPONENT);

    internal static (int Mantissa, int Exponent) FromInt(int value) => RoundToNineDigits(value, 0);

    /* Truncated towards zero, saturating at int's range, and 0 for NaN and the infinities. */
    internal static int ToInt((int Mantissa, int Exponent) value)
    {
        if (!IsFinite(value) || IsZero(value) || (value.Exponent < 0))
        {
            return 0;
        }
        BigInteger Whole = (value.Exponent > (DIGIT_COUNT + 1)) ? BigInteger.Pow(10, DIGIT_COUNT + 2)
            : TruncateToWhole(value.Mantissa, value.Exponent);
        Whole = IsNegative(value) ? -BigInteger.Abs(Whole) : BigInteger.Abs(Whole);
        return (int)BigInteger.Clamp(Whole, int.MinValue, int.MaxValue);
    }

    internal static (int Mantissa, int Exponent) Scale((int Mantissa, int Exponent) value, int power)
    {
        if (!IsFinite(value) || IsZero(value))
        {
            return value;
        }
        return RoundToNineDigits(value.Mantissa, (long)value.Exponent + power - MANTISSA_EXPONENT);
    }

    /* Arithmetic. */
    internal static (int Mantissa, int Exponent) Negate((int Mantissa, int Exponent) value) =>
        IsNaN(value) ? value : (-value.Mantissa, value.Exponent);

    internal static (int Mantissa, int Exponent) Add((int Mantissa, int Exponent) left,
        (int Mantissa, int Exponent) right)
    {
        if (IsNaN(left) || IsNaN(right))
        {
            return NAN;
        }
        if (IsInfinity(left))
        {
            return (IsInfinity(right) && (IsNegative(left) != IsNegative(right))) ? NAN : left;
        }
        if (IsInfinity(right))
        {
            return right;
        }
        if (IsZero(left))
        {
            return right;
        }
        if (IsZero(right))
        {
            return left;
        }

        long Spread = (long)left.Exponent - right.Exponent;
        if (Math.Abs(Spread) > SUM_EXPONENT_SPREAD)
        {
            return (Spread > 0) ? left : right;
        }
        int Low = Math.Min(left.Exponent, right.Exponent);
        BigInteger Sum = (left.Mantissa * BigInteger.Pow(10, left.Exponent - Low))
            + (right.Mantissa * BigInteger.Pow(10, right.Exponent - Low));
        return RoundToNineDigits(Sum, (long)Low - MANTISSA_EXPONENT);
    }

    internal static (int Mantissa, int Exponent) Subtract((int Mantissa, int Exponent) left,
        (int Mantissa, int Exponent) right) => Add(left, Negate(right));

    /* A product's or quotient's sign is negative when exactly one operand is, zero counting as not negative. */
    internal static (int Mantissa, int Exponent) Multiply((int Mantissa, int Exponent) left,
        (int Mantissa, int Exponent) right)
    {
        bool IsResultNegative = IsNegative(left) != IsNegative(right);
        if (IsNaN(left) || IsNaN(right) || (IsInfinity(left) && IsZero(right))
            || (IsInfinity(right) && IsZero(left)))
        {
            return NAN;
        }
        if (IsInfinity(left) || IsInfinity(right))
        {
            return Infinity(IsResultNegative);
        }
        if (IsZero(left) || IsZero(right))
        {
            return ZERO;
        }
        return RoundToNineDigits((BigInteger)left.Mantissa * right.Mantissa,
            (long)left.Exponent + right.Exponent - (2 * MANTISSA_EXPONENT));
    }

    internal static (int Mantissa, int Exponent) Divide((int Mantissa, int Exponent) left,
        (int Mantissa, int Exponent) right)
    {
        bool IsResultNegative = IsNegative(left) != IsNegative(right);
        if (IsNaN(left) || IsNaN(right) || (IsInfinity(left) && IsInfinity(right))
            || (IsZero(left) && IsZero(right)))
        {
            return NAN;
        }
        if (IsInfinity(left))
        {
            return Infinity(IsResultNegative);
        }
        if (IsInfinity(right))
        {
            return ZERO;
        }
        if (IsZero(right))
        {
            return Infinity(IsResultNegative);
        }
        if (IsZero(left))
        {
            return ZERO;
        }
        /* The quotient's digits past the ones worked out only ever lower it, and never across the halfway point
         * between two nine digit values, which is a whole number of the last digit kept. */
        BigInteger Quotient = BigInteger.Abs(left.Mantissa) * BigInteger.Pow(10, QUOTIENT_EXTRA_DIGITS)
            / BigInteger.Abs(right.Mantissa);
        return RoundToNineDigits(IsResultNegative ? -Quotient : Quotient,
            (long)left.Exponent - right.Exponent - QUOTIENT_EXTRA_DIGITS);
    }

    /* The truncated remainder, with the dividend's sign. Both are whole numbers of the divisor's unit, so it is
     * (A * 10^d) mod B of the magnitudes, d being the difference of the exponents. */
    internal static (int Mantissa, int Exponent) Remainder((int Mantissa, int Exponent) left,
        (int Mantissa, int Exponent) right)
    {
        if (IsNaN(left) || IsNaN(right) || IsInfinity(left) || IsZero(right))
        {
            return NAN;
        }
        if (IsInfinity(right) || IsZero(left) || (left.Exponent < right.Exponent))
        {
            return left;
        }
        BigInteger Divisor = BigInteger.Abs(right.Mantissa);
        BigInteger Rest = BigInteger.Abs(left.Mantissa) * BigInteger.ModPow(10, left.Exponent - right.Exponent,
            Divisor) % Divisor;
        return RoundToNineDigits(IsNegative(left) ? -Rest : Rest, (long)right.Exponent - MANTISSA_EXPONENT);
    }

    /* The root of mantissa * 10^(8 + parity), an integer whose root is never halfway between two, at half the
     * exponent. */
    internal static (int Mantissa, int Exponent) SquareRoot((int Mantissa, int Exponent) value)
    {
        if (IsNaN(value) || IsNegative(value))
        {
            return NAN;
        }
        if (IsZero(value) || IsInfinity(value))
        {
            return value;
        }
        int Half = (int)Math.Floor(value.Exponent / 2.0);
        int Parity = value.Exponent - (2 * Half);
        BigInteger Radicand = value.Mantissa * BigInteger.Pow(10, MANTISSA_EXPONENT + Parity);
        BigInteger Root = (BigInteger)Math.Sqrt((double)Radicand);
        while ((Root * Root) > Radicand)
        {
            Root--;
        }
        while (((Root + 1) * (Root + 1)) <= Radicand)
        {
            Root++;
        }
        if ((Radicand - (Root * Root)) > Root)
        {
            Root++;
        }
        return RoundToNineDigits(Root, (long)Half - MANTISSA_EXPONENT);
    }

    /* Rounding. */
    internal static (int Mantissa, int Exponent) Round((int Mantissa, int Exponent) value,
        DecimalRoundingMode mode) => RoundToUnit(value, 0, mode);

    internal static (int Mantissa, int Exponent) RoundToDecimals((int Mantissa, int Exponent) value,
        int decimals) => RoundToUnit(value, decimals, DecimalRoundingMode.HalfAwayFromZero);

    /* Comparison. -1, 0 or 1, or null where either is NaN, which has no order. */
    internal static int? Compare((int Mantissa, int Exponent) left, (int Mantissa, int Exponent) right)
    {
        if (IsNaN(left) || IsNaN(right))
        {
            return null;
        }
        int LeftSign = Math.Sign(left.Mantissa);
        int RightSign = Math.Sign(right.Mantissa);
        if (LeftSign != RightSign)
        {
            return Math.Sign(LeftSign - RightSign);
        }
        if (LeftSign == 0)
        {
            return 0;
        }
        if (IsInfinity(left) || IsInfinity(right))
        {
            return (IsInfinity(left) && IsInfinity(right)) ? 0 : (IsInfinity(left) ? LeftSign : -LeftSign);
        }
        if (Math.Abs((long)left.Exponent - right.Exponent) > SUM_EXPONENT_SPREAD)
        {
            return (left.Exponent > right.Exponent) ? LeftSign : -LeftSign;
        }
        int Low = Math.Min(left.Exponent, right.Exponent);
        return (left.Mantissa * BigInteger.Pow(10, left.Exponent - Low))
            .CompareTo(right.Mantissa * BigInteger.Pow(10, right.Exponent - Low));
    }


    // Private static methods.
    /* The value rounded to a whole number of 10^-decimals. */
    private static (int Mantissa, int Exponent) RoundToUnit((int Mantissa, int Exponent) value, int decimals,
        DecimalRoundingMode mode)
    {
        if (!IsFinite(value) || IsZero(value))
        {
            return value;
        }
        /* How many of the mantissa's digits lie below the unit. */
        long DroppedDigits = MANTISSA_EXPONENT - (long)value.Exponent - decimals;
        if (DroppedDigits <= 0)
        {
            return value;
        }

        BigInteger Magnitude = Math.Abs(value.Mantissa);
        BigInteger Whole = 0;
        bool IsDroppedNonZero = true;
        bool IsHalfOrMore = false;
        if (DroppedDigits <= DIGIT_COUNT + 1)
        {
            BigInteger Scale = BigInteger.Pow(10, (int)DroppedDigits);
            Whole = BigInteger.DivRem(Magnitude, Scale, out BigInteger Dropped);
            IsDroppedNonZero = !Dropped.IsZero;
            IsHalfOrMore = (Dropped * 2) >= Scale;
        }

        bool IsStepNeeded = mode switch
        {
            DecimalRoundingMode.TowardsZero => false,
            DecimalRoundingMode.Down => IsNegative(value) && IsDroppedNonZero,
            DecimalRoundingMode.Up => !IsNegative(value) && IsDroppedNonZero,
            _ => IsHalfOrMore
        };
        if (IsStepNeeded)
        {
            Whole++;
        }
        return RoundToNineDigits(IsNegative(value) ? -Whole : Whole, -(long)decimals);
    }

    private static BigInteger TruncateToWhole(int mantissa, int exponent)
    {
        BigInteger Magnitude = Math.Abs(mantissa);
        int Shift = exponent - MANTISSA_EXPONENT;
        return (Shift >= 0) ? Magnitude * BigInteger.Pow(10, Shift) : Magnitude / BigInteger.Pow(10, -Shift);
    }
}
