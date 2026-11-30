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

    /* Below this exponent a power is held as the smallest fixed point magnitude of its sign, which keeps both
     * neighbours of ten raised to it, and of e raised to a negative one; e raised to a positive one comes out
     * as exactly 1, its nearest decimal. */
    private const int TINY_EXPONENT = MANTISSA_EXPONENT - HighPrecision.DIGITS + DIGIT_COUNT;

    /* An exact value within 10^-EXACT_PLACES of a unit of a nine digit decimal is taken to be that decimal: a
     * logarithm whose exact value has nine digits, such as log2(8) = 3, comes out of the fixed point a few
     * units of its last place away, and no other comes anywhere near that close. */
    private const int EXACT_PLACES = 30;

    private static readonly BigInteger MANTISSA_SCALE = TwoIntDecimal.MIN_MANTISSA;
    private const int MANTISSA_SCALE_INT = TwoIntDecimal.MIN_MANTISSA;

    /* From this exponent a power's result is past every exponent the format has, unless the value is 1. */
    private const int LARGE_POWER_EXPONENT = 30;
    private const int LARGEST_POWER_SHIFT = 100;

    /* Below this exponent an angle is under 10^-21, and its sine and tangent are itself to the nearest decimal;
     * from it on, the fixed point resolves which side of the angle they lie on, or snaps them to it. */
    private const int TINY_ANGLE_EXPONENT = -21;

    /* Below this exponent a value is under 10^-30 and its arc sine and arc tangent are within 10^-60 of it,
     * and so is a quotient's arc tangent, below 10^-24, this many decades below 1 or more. */
    private const int TINY_ARC_EXPONENT = -30;
    private const int TINY_QUOTIENT_DECADES = 25;

    /* Below this exponent a value is under 10^-21, and its hyperbolic sine and tangent are itself and its
     * hyperbolic cosine 1, within 10^-42, as TINY_ANGLE_EXPONENT has it; from this one on it is at least 10^10,
     * past where e^|x| / 2 is an infinity. From HYPERBOLIC_LIMIT on, e^-|x| is below 10^-60 of e^|x|, so that
     * sinh and cosh are e^|x| / 2 and tanh is 1. */
    private const int TINY_HYPERBOLIC_EXPONENT = -21;
    private const int HUGE_HYPERBOLIC_EXPONENT = 10;
    private const int HYPERBOLIC_LIMIT = 70;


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

    /* The degree-th root, of the value's sign, with the special values TwoIntDecimalMath documents: NaN for
     * NaN, for the degree 0 or int.MinValue and for an even root of a negative value, the value itself for the
     * degree 1, and for a negative degree, the reciprocal of the root, Infinity for zero and zero for an
     * infinity. */
    internal static FaithfulRange RootN((int Mantissa, int Exponent) value, int degree)
    {
        if (ExactDecimal.IsNaN(value) || (degree == 0) || (degree == int.MinValue)
            || (ExactDecimal.IsNegative(value) && ((degree % 2) == 0)))
        {
            return Both(ExactDecimal.NAN);
        }
        if (degree == 1)
        {
            return Both(value);
        }
        if (ExactDecimal.IsZero(value))
        {
            return Both((degree < 0) ? ExactDecimal.Infinity(false) : ExactDecimal.ZERO);
        }
        if (ExactDecimal.IsInfinity(value))
        {
            return Both((degree < 0) ? ExactDecimal.ZERO : value);
        }
        BigInteger Logarithm = HighPrecision.FromFraction(GetNaturalLogarithm(GetMagnitude(value)),
            HighPrecision.LN_10);
        return Signed(AroundPowerOfTen(HighPrecision.FloorDivide(Logarithm, degree)),
            Math.Sign(value.Mantissa));
    }

    /* value^power, negative for a negative value to an odd whole power, with the special values
     * TwoIntDecimalMath documents: 1 for a power of 0 and for the value 1, even with NaN; NaN for NaN, and for
     * a negative value to a power which is not whole; to an infinite power, 1 for -1, Infinity where the
     * magnitude grows and 0 where it shrinks; for an infinite value, an infinity to a positive power and 0 to a
     * negative one; and for zero, 0 to a positive power and Infinity to a negative one. */
    internal static FaithfulRange Pow((int Mantissa, int Exponent) value, (int Mantissa, int Exponent) power)
    {
        (int Mantissa, int Exponent) One = (TwoIntDecimal.MIN_MANTISSA, 0);
        if (ExactDecimal.IsZero(power) || (value == One))
        {
            return Both(One);
        }
        if (ExactDecimal.IsNaN(value) || ExactDecimal.IsNaN(power))
        {
            return Both(ExactDecimal.NAN);
        }
        bool IsPowerPositive = power.Mantissa > 0;
        if (ExactDecimal.IsInfinity(power))
        {
            if (GetMagnitude(value) == One)
            {
                return Both(One);
            }
            bool IsAboveOne = ExactDecimal.IsInfinity(value) || (value.Exponent > 0)
                || ((value.Exponent == 0) && (Math.Abs(value.Mantissa) > TwoIntDecimal.MIN_MANTISSA));
            return Both((IsAboveOne == IsPowerPositive) ? ExactDecimal.Infinity(false) : ExactDecimal.ZERO);
        }

        bool IsWhole = (power.Exponent >= MANTISSA_EXPONENT) || ((power.Exponent >= 0)
            && ((Math.Abs(power.Mantissa) % DecimalPowerOfTen(MANTISSA_EXPONENT - power.Exponent)) == 0));
        bool IsOdd = IsWhole && (power.Exponent <= MANTISSA_EXPONENT)
            && (((Math.Abs(power.Mantissa) / DecimalPowerOfTen(MANTISSA_EXPONENT - power.Exponent)) % 2) == 1);
        int Sign = (ExactDecimal.IsNegative(value) && IsOdd) ? -1 : 1;
        if (ExactDecimal.IsInfinity(value))
        {
            return Both(IsPowerPositive ? ExactDecimal.Infinity(Sign < 0) : ExactDecimal.ZERO);
        }
        if (ExactDecimal.IsZero(value))
        {
            return Both(IsPowerPositive ? ExactDecimal.ZERO : ExactDecimal.Infinity(false));
        }
        if (ExactDecimal.IsNegative(value) && !IsWhole)
        {
            return Both(ExactDecimal.NAN);
        }

        /* z = y log10|x|, which past a power of 10^30 is beyond any exponent, |log10|x|| being at least
         * 4.3 * 10^-10 for any x but 1 and -1, where it is 0. */
        BigInteger Logarithm = HighPrecision.FromFraction(GetNaturalLogarithm(GetMagnitude(value)),
            HighPrecision.LN_10);
        if (Logarithm.IsZero)
        {
            return Both(Signed(One, Sign));
        }
        if (power.Exponent >= LARGE_POWER_EXPONENT)
        {
            bool IsGrowing = (Logarithm.Sign > 0) == IsPowerPositive;
            return Both(IsGrowing ? Signed(ExactDecimal.Infinity(false), Sign) : ExactDecimal.ZERO);
        }
        /* Scaled is below 10^80, so a shift past LARGEST_POWER_SHIFT leaves 0 or -1 of the fixed point's last
         * place, as that shift does. */
        BigInteger Scaled = Logarithm * power.Mantissa;
        int Shift = power.Exponent - MANTISSA_EXPONENT;
        BigInteger Power = (Shift >= 0) ? (Scaled * BigInteger.Pow(10, Shift))
            : HighPrecision.FloorDivide(Scaled, BigInteger.Pow(10, Math.Min(-Shift, LARGEST_POWER_SHIFT)));
        return Signed(AroundPowerOfTen(Power), Sign);
    }

    /* sin, cos and tan of an angle in radians, with the special values TwoIntDecimalMath documents: NaN for
     * NaN, for an infinity and for a magnitude of 10^9 or more, and at 0 the values 0, 1 and 0. */
    internal static FaithfulRange Sin((int Mantissa, int Exponent) radians) =>
        Trigonometric(radians, false, false);

    internal static FaithfulRange Cos((int Mantissa, int Exponent) radians) =>
        Trigonometric(radians, true, false);

    internal static FaithfulRange Tan((int Mantissa, int Exponent) radians) =>
        Trigonometric(radians, false, true);

    /* atan(value), and atan2(y, x), the angle of the point (x, y), with these special values: NaN for a NaN;
     * pi/2 of y's sign where only y is infinite, 0 where only x is +Infinity and pi of y's sign, +pi for 0,
     * where it is -Infinity, and pi/4 or 3pi/4 of y's sign where both are infinite; for y = 0, pi where x is
     * negative and 0 where it is not; and pi/2 of y's sign for x = 0. atan(value) is atan2(value, 1). */
    internal static FaithfulRange Atan((int Mantissa, int Exponent) value) =>
        Atan2(value, (MANTISSA_SCALE_INT, 0));

    internal static FaithfulRange Atan2((int Mantissa, int Exponent) y, (int Mantissa, int Exponent) x)
    {
        if (ExactDecimal.IsNaN(y) || ExactDecimal.IsNaN(x))
        {
            return Both(ExactDecimal.NAN);
        }
        int YSign = ExactDecimal.IsNegative(y) ? -1 : 1;
        if (ExactDecimal.IsInfinity(y))
        {
            BigInteger Direction = !ExactDecimal.IsInfinity(x) ? (HighPrecision.PI / 2)
                : ExactDecimal.IsNegative(x) ? (3 * HighPrecision.PI / 4) : (HighPrecision.PI / 4);
            return Signed(Around(Direction), YSign);
        }
        if (ExactDecimal.IsInfinity(x) || ExactDecimal.IsZero(y))
        {
            return ExactDecimal.IsNegative(x) ? Signed(Around(HighPrecision.PI), YSign)
                : Both(ExactDecimal.ZERO);
        }
        if (ExactDecimal.IsZero(x))
        {
            return Signed(Around(HighPrecision.PI / 2), YSign);
        }

        /* The angle is n pi/2 + s atan(t), t being the smaller magnitude over the larger. */
        (int Mantissa, int Exponent) YMagnitude = GetMagnitude(y);
        (int Mantissa, int Exponent) XMagnitude = GetMagnitude(x);
        bool IsSwapped = (YMagnitude.Exponent > XMagnitude.Exponent) || ((YMagnitude.Exponent
            == XMagnitude.Exponent) && (YMagnitude.Mantissa > XMagnitude.Mantissa));
        (int Mantissa, int Exponent) Small = IsSwapped ? XMagnitude : YMagnitude;
        (int Mantissa, int Exponent) Large = IsSwapped ? YMagnitude : XMagnitude;
        bool IsXNegative = ExactDecimal.IsNegative(x);
        int Turns = IsSwapped ? 1 : (IsXNegative ? 2 : 0);
        int TangentSign = (IsSwapped != IsXNegative) ? -1 : 1;
        long Decades = (long)Large.Exponent - Small.Exponent;
        if ((Turns == 0) && (Decades >= TINY_QUOTIENT_DECADES))
        {
            return Signed(AroundQuotient(Small, Large), YSign);
        }
        BigInteger Tangent = (Decades >= TINY_QUOTIENT_DECADES) ? BigInteger.Zero
            : (Small.Mantissa * BigInteger.Pow(10, HighPrecision.DIGITS + DIGIT_COUNT) / Large.Mantissa)
                / BigInteger.Pow(10, (int)Decades + DIGIT_COUNT);
        BigInteger Angle = (Turns * (HighPrecision.PI / 2)) + (TangentSign * HighPrecision.Atan(Tangent));
        return Signed(Around(Angle), YSign);
    }

    /* asin(value) and acos(value): NaN for NaN and beyond -1 and 1, and acos(1) is 0; below 10^-30 in size an
     * arc sine is the value itself. */
    internal static FaithfulRange Asin((int Mantissa, int Exponent) value)
    {
        if (IsOutsideUnit(value))
        {
            return Both(ExactDecimal.NAN);
        }
        if (ExactDecimal.IsZero(value) || (value.Exponent < TINY_ARC_EXPONENT))
        {
            return Both(value);
        }
        return Around(HighPrecision.Asin(ToFixedPoint(value)));
    }

    internal static FaithfulRange Acos((int Mantissa, int Exponent) value)
    {
        if (IsOutsideUnit(value))
        {
            return Both(ExactDecimal.NAN);
        }
        if (value == (MANTISSA_SCALE_INT, 0))
        {
            return Both(ExactDecimal.ZERO);
        }
        BigInteger Fixed = (value.Exponent < TINY_ARC_EXPONENT) ? BigInteger.Zero : ToFixedPoint(value);
        return Around(HighPrecision.Acos(Fixed));
    }

    /* sinh(value), cosh(value) and tanh(value): NaN for NaN; for an infinity, an infinity of its sign,
     * +Infinity and 1 of its sign; and at 0, 0, 1 and 0. */
    internal static FaithfulRange Sinh((int Mantissa, int Exponent) value) => Hyperbolic(value, false, false);

    internal static FaithfulRange Cosh((int Mantissa, int Exponent) value) => Hyperbolic(value, true, false);

    internal static FaithfulRange Tanh((int Mantissa, int Exponent) value) => Hyperbolic(value, false, true);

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

    /* Ten raised to a power in fixed point, whose result is taken to be a nine digit decimal where it lies
     * within 10^-EXACT_PLACES of a unit of one, as a root or a power with an exact result comes out of the
     * fixed point a few units of its last place away. */
    private static FaithfulRange AroundPowerOfTen(BigInteger power)
    {
        BigInteger Whole = HighPrecision.FloorDivide(power, HighPrecision.ONE);
        BigInteger Mantissa = HighPrecision.Pow10(power - HighPrecision.FromInteger(Whole)) * MANTISSA_SCALE;
        BigInteger Below = HighPrecision.FloorDivide(Mantissa, HighPrecision.ONE);
        BigInteger Distance = Mantissa - HighPrecision.FromInteger(Below);
        BigInteger Closeness = BigInteger.Pow(10, EXACT_PLACES);
        if ((HighPrecision.ONE - Distance) * Closeness < HighPrecision.ONE)
        {
            Below++;
            Distance = BigInteger.Zero;
        }
        else if (Distance * Closeness < HighPrecision.ONE)
        {
            Distance = BigInteger.Zero;
        }
        (int, int) Lower = Saturate(Below, Whole);
        (int, int) Upper = Distance.IsZero ? Lower : Saturate(Below + 1, Whole);
        return new(Lower, Upper, (Lower == Upper) ? 0 : HighPrecision.ToDouble(Distance));
    }

    /* The sine or cosine of an angle, or its tangent, the sine over the cosine. An angle below 10^-22 in size
     * is its own sine and tangent, and its cosine is 1, each within 10^-44, far nearer than EXACT_PLACES. */
    private static FaithfulRange Trigonometric((int Mantissa, int Exponent) radians, bool isCosine,
        bool isTangent)
    {
        if (ExactDecimal.IsNaN(radians) || ExactDecimal.IsInfinity(radians)
            || (radians.Exponent > TwoIntDecimal.MANTISSA_EXPONENT))
        {
            return Both(ExactDecimal.NAN);
        }
        if (ExactDecimal.IsZero(radians) || (radians.Exponent < TINY_ANGLE_EXPONENT))
        {
            return Both((isCosine && !isTangent) ? (TwoIntDecimal.MIN_MANTISSA, 0) : radians);
        }
        BigInteger Angle = radians.Mantissa * BigInteger.Pow(10, HighPrecision.DIGITS + radians.Exponent
            - MANTISSA_EXPONENT);
        if (isTangent)
        {
            BigInteger Cosine = HighPrecision.Cos(Angle);
            BigInteger Sine = HighPrecision.Sin(Angle);
            return Around(HighPrecision.FromFraction((Cosine.Sign < 0) ? -Sine : Sine, BigInteger.Abs(Cosine)));
        }
        return Around(isCosine ? HighPrecision.Cos(Angle) : HighPrecision.Sin(Angle));
    }

    /* The hyperbolic sine or cosine of a value, or its tangent, the sine over the cosine, from E = e^|x| and
     * 1/E in fixed point, below HYPERBOLIC_LIMIT, and from e^|x| / 2 = 10^((|x| - ln 2) / ln 10) from there
     * on. */
    private static FaithfulRange Hyperbolic((int Mantissa, int Exponent) value, bool isCosine, bool isTangent)
    {
        if (ExactDecimal.IsNaN(value))
        {
            return Both(ExactDecimal.NAN);
        }
        if (ExactDecimal.IsZero(value) || (value.Exponent < TINY_HYPERBOLIC_EXPONENT))
        {
            return Both(isCosine ? (TwoIntDecimal.MIN_MANTISSA, 0) : value);
        }
        int Sign = (isCosine || !ExactDecimal.IsNegative(value)) ? 1 : -1;
        bool IsHuge = ExactDecimal.IsInfinity(value) || (value.Exponent >= HUGE_HYPERBOLIC_EXPONENT);
        BigInteger Magnitude = IsHuge ? BigInteger.Zero : Math.Abs(value.Mantissa)
            * BigInteger.Pow(10, HighPrecision.DIGITS + value.Exponent - MANTISSA_EXPONENT);
        bool IsLarge = IsHuge || (Magnitude >= HighPrecision.FromInteger(HYPERBOLIC_LIMIT));
        if (isTangent && IsLarge)
        {
            return Both((Sign * TwoIntDecimal.MIN_MANTISSA, 0));
        }
        if (IsHuge)
        {
            return Both(ExactDecimal.Infinity(Sign < 0));
        }
        if (IsLarge)
        {
            return Signed(AroundPowerOfTen(HighPrecision.FromFraction(Magnitude - HighPrecision.LN_2,
                HighPrecision.LN_10)), Sign);
        }

        BigInteger Power = HighPrecision.FromFraction(Magnitude, HighPrecision.LN_10);
        BigInteger Whole = HighPrecision.FloorDivide(Power, HighPrecision.ONE);
        BigInteger Raised = HighPrecision.Pow10(Power - HighPrecision.FromInteger(Whole))
            * BigInteger.Pow(10, (int)Whole);
        BigInteger Inverse = HighPrecision.FromFraction(HighPrecision.ONE, Raised);
        BigInteger Exact = isTangent ? HighPrecision.FromFraction(Raised - Inverse, Raised + Inverse)
            : (isCosine ? (Raised + Inverse) : (Raised - Inverse)) / 2;
        return Around(Sign * Exact);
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

    private static FaithfulRange Signed(FaithfulRange range, int sign) =>
        new(Signed(range.Lower, sign), Signed(range.Upper, sign), range.LowerDistance);

    private static (int Mantissa, int Exponent) GetMagnitude((int Mantissa, int Exponent) value) =>
        (Math.Abs(value.Mantissa), value.Exponent);

    private static int DecimalPowerOfTen(int exponent) => (int)BigInteger.Pow(10, exponent);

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

    /* The two nine digit decimals either side of a quotient of two magnitudes, or the one it is. */
    private static FaithfulRange AroundQuotient((int Mantissa, int Exponent) numerator,
        (int Mantissa, int Exponent) denominator)
    {
        int Places = (numerator.Mantissa >= denominator.Mantissa) ? MANTISSA_EXPONENT : DIGIT_COUNT;
        BigInteger Below = BigInteger.DivRem(numerator.Mantissa * BigInteger.Pow(10, Places),
            denominator.Mantissa, out BigInteger Rest);
        BigInteger Exponent = (BigInteger)numerator.Exponent - denominator.Exponent - Places
            + MANTISSA_EXPONENT;
        (int, int) Lower = Saturate(Below, Exponent);
        (int, int) Upper = Rest.IsZero ? Lower : Saturate(Below + 1, Exponent);
        /* Where both neighbours saturate alike, the distance between them means nothing. */
        return new(Lower, Upper, (Lower == Upper) ? 0 : ((double)Rest / denominator.Mantissa));
    }

    /* Whether a value is NaN, an infinity or beyond -1 and 1. */
    private static bool IsOutsideUnit((int Mantissa, int Exponent) value) => ExactDecimal.IsNaN(value)
        || ExactDecimal.IsInfinity(value) || (value.Exponent > 0)
        || ((value.Exponent == 0) && (Math.Abs(value.Mantissa) > MANTISSA_SCALE_INT));

    /* A value from -1 to 1 of an exponent from TINY_ARC_EXPONENT up, in HighPrecision's fixed point. */
    private static BigInteger ToFixedPoint((int Mantissa, int Exponent) value) =>
        value.Mantissa * BigInteger.Pow(10, HighPrecision.DIGITS + value.Exponent - MANTISSA_EXPONENT);
}
