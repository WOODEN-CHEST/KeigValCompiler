namespace KeigValCompiler.Semantician;

/* The mathematical functions over TwoIntDecimal.
 *
 * TwoIntDecimal itself holds the number and the operations which are exact or correctly rounded: the
 * four arithmetic operators, the remainder, comparison and the rounding family, each a decimal
 * program. Sqrt here is one too, and rounds correctly. Cbrt, NthRoot, Pow, Exp10, Exp, the logarithms and
 * the trigonometric functions and their inverses are programs as well, each within one unit in the last
 * place and exact where its exact result has nine digits. Everything else here approximates, and is not a
 * program yet: each function is a C# loop over TwoIntDecimal's operators and those programs, which the
 * backend cannot write out as it is. They are to become decimal programs too, one family at a time.
 *
 * Until then, every algorithm whose accuracy grows with the amount of work it does takes an
 * iteration count, with an overload that uses the default below, chosen to reach the nine digits the
 * format can hold. The counts are internal: the library takes none.
 *
 * Accuracy the algorithms lose, sampled against exact values, which gives a floor on the worst case
 * rather than a bound: the hyperbolic functions lose digits through their own arithmetic, although Exp,
 * which they go through, no longer does.
 *
 * As in TwoIntDecimal, nothing here throws. Undefined results are NaN and out-of-range results are
 * an infinity or zero. */
internal static class TwoIntDecimalMath
{
    // Internal static fields.
    /* The default iteration count. The hyperbolic sine's series adds more than a digit per term. */
    internal const int DEFAULT_SERIES_ITERATIONS = 24;

    internal const int MIN_SERIES_ITERATIONS = 1;
    internal const int MAX_SERIES_ITERATIONS = 1_000;


    // Private static fields.
    /* Constants. */
    private static readonly TwoIntDecimal DEGREES_TO_RADIANS = TwoIntDecimal.FromComponents(174_532_925, -2);
    private static readonly TwoIntDecimal RADIANS_TO_DEGREES = TwoIntDecimal.FromComponents(572_957_795, 1);

    /* The degrees whose roots are worked out by another operation. */
    private const int SQUARE_DEGREE = 2;
    private const int CUBE_DEGREE = 3;
    private const int RECIPROCAL_DEGREE = -1;

    /* Past this the hyperbolic tangent is one to every digit the format has. */
    private static readonly TwoIntDecimal TANH_SATURATION_POINT =
        TwoIntDecimal.FromComponents(120_000_000, 1);

    // Internal methods.
    /* Roots. */
    /* Correctly rounded, and exact for every square, by the program in DecimalSquareRoot, which needs no
     * iterations. */
    internal static TwoIntDecimal Sqrt(TwoIntDecimal dec) => TwoIntDecimalPrograms.SquareRoot(dec);

    /* Within one unit in the last place, and exact for every cube, by the program in DecimalCubeRoot, which
     * needs no iterations. */
    internal static TwoIntDecimal Cbrt(TwoIntDecimal dec) => TwoIntDecimalPrograms.CubeRoot(dec);

    /* Within one unit in the last place, by the program in DecimalPower, which needs no iterations. Degrees 2
     * and 3 are Sqrt and Cbrt, and -1 the reciprocal, so that a root gives what those give: a program cannot
     * call another, so the choice is made here, and the backend has to make it the same way. */
    internal static TwoIntDecimal NthRoot(TwoIntDecimal dec, int degree) => degree switch
    {
        SQUARE_DEGREE => Sqrt(dec),
        CUBE_DEGREE => Cbrt(dec),
        RECIPROCAL_DEGREE => TwoIntDecimal.One / dec,
        _ => TwoIntDecimalPrograms.RootN(dec, degree)
    };

    /* Powers. Within one unit in the last place, and exact where the exact result has nine digits, by the
     * program in DecimalPower, which works y log10|x| out to about 4 * 10^-12 and needs no iterations. A whole
     * power goes through it too, rather than being squared out, which rounds at every multiplication. */
    internal static TwoIntDecimal Pow(TwoIntDecimal dec, TwoIntDecimal power) =>
        TwoIntDecimalPrograms.Pow(dec, power);

    /* Within one unit in the last place, by the program in DecimalExponential, which works the power times
     * log10(e) out exactly enough that a large power keeps the digits of its fraction. */
    internal static TwoIntDecimal Exp(TwoIntDecimal dec) => TwoIntDecimalPrograms.Exp(dec);

    /* Within one unit in the last place, and exact for a whole power, by the program in DecimalExponential. */
    internal static TwoIntDecimal Exp10(TwoIntDecimal power) => TwoIntDecimalPrograms.Exp10(power);

    /* Logarithms. Each within one unit in the last place, and exact where the exact result has nine
     * digits, by the programs in DecimalLogarithm. NaN and the negative values give NaN, zero gives
     * -Infinity and Infinity gives Infinity. */
    internal static TwoIntDecimal Log10(TwoIntDecimal dec) => TwoIntDecimalPrograms.Log10(dec);

    internal static TwoIntDecimal Log(TwoIntDecimal dec) => TwoIntDecimalPrograms.Log(dec);

    internal static TwoIntDecimal Log2(TwoIntDecimal dec) => TwoIntDecimalPrograms.Log2(dec);

    /* Within one unit in the last place too, by the program in DecimalLogarithm, which works both
     * logarithms out to twelve digits before it divides. The special values are what the quotient of
     * the two logarithms gives. */
    internal static TwoIntDecimal Log(TwoIntDecimal value, TwoIntDecimal numberBase) =>
        TwoIntDecimalPrograms.Log(value, numberBase);

    /* Angles. */
    internal static TwoIntDecimal DegToRad(TwoIntDecimal deg) => deg * DEGREES_TO_RADIANS;

    internal static TwoIntDecimal RadToDeg(TwoIntDecimal rad) => rad * RADIANS_TO_DEGREES;

    /* Trigonometry. Sin, Cos and Tan are each within one unit in the last place over every angle below 10^9 in
     * size, and exact at 0, by the programs in DecimalTrigonometry, which reduce the angle by a pi/2 of
     * twenty-seven digits and need no iterations. NaN, the infinities and angles from 10^9 on give NaN. */
    internal static TwoIntDecimal Sin(TwoIntDecimal radians) => TwoIntDecimalPrograms.Sin(radians);

    internal static TwoIntDecimal Cos(TwoIntDecimal radians) => TwoIntDecimalPrograms.Cos(radians);

    internal static TwoIntDecimal Tan(TwoIntDecimal radians) => TwoIntDecimalPrograms.Tan(radians);

    /* Asin, Acos, Atan and Atan2 are each within one unit in the last place, and exact where the angle is 0,
     * by the programs in DecimalInverseTrigonometry, which work an arc tangent out from a table of those of the
     * tenths and a short series and need no iterations, Asin and Acos working sqrt(1 - x^2) out to about
     * eighteen digits first. NaN gives NaN, and so does a value beyond -1 and 1 for Asin and Acos. */
    internal static TwoIntDecimal Asin(TwoIntDecimal dec) => TwoIntDecimalPrograms.Asin(dec);

    internal static TwoIntDecimal Acos(TwoIntDecimal dec) => TwoIntDecimalPrograms.Acos(dec);

    internal static TwoIntDecimal Atan(TwoIntDecimal dec) => TwoIntDecimalPrograms.Atan(dec);

    internal static TwoIntDecimal Atan2(TwoIntDecimal y, TwoIntDecimal x) => TwoIntDecimalPrograms.Atan2(y, x);

    /* Hyperbolic functions. */
    internal static TwoIntDecimal Sinh(TwoIntDecimal dec) => Sinh(dec, DEFAULT_SERIES_ITERATIONS);

    internal static TwoIntDecimal Sinh(TwoIntDecimal dec, int iterations)
    {
        if (!TwoIntDecimal.IsFinite(dec) || TwoIntDecimal.IsZero(dec))
        {
            return dec;
        }

        /* Near zero the two exponentials are almost equal and subtracting them would throw away
         * most of the digits, so the series is used instead. */
        if (TwoIntDecimal.Abs(dec) < TwoIntDecimal.Half)
        {
            return SinhSeries(dec, iterations);
        }

        TwoIntDecimal Raised = Exp(dec);
        return (Raised - (TwoIntDecimal.One / Raised)) * TwoIntDecimal.Half;
    }

    internal static TwoIntDecimal Cosh(TwoIntDecimal dec) => Cosh(dec, DEFAULT_SERIES_ITERATIONS);

    internal static TwoIntDecimal Cosh(TwoIntDecimal dec, int iterations)
    {
        if (TwoIntDecimal.IsNaN(dec))
        {
            return TwoIntDecimal.NaN;
        }
        if (TwoIntDecimal.IsInfinity(dec))
        {
            return TwoIntDecimal.PositiveInfinity;
        }

        TwoIntDecimal Raised = Exp(dec);
        if (TwoIntDecimal.IsInfinity(Raised))
        {
            return TwoIntDecimal.PositiveInfinity;
        }
        return (Raised + (TwoIntDecimal.One / Raised)) * TwoIntDecimal.Half;
    }

    internal static TwoIntDecimal Tanh(TwoIntDecimal dec) => Tanh(dec, DEFAULT_SERIES_ITERATIONS);

    internal static TwoIntDecimal Tanh(TwoIntDecimal dec, int iterations)
    {
        if (TwoIntDecimal.IsNaN(dec))
        {
            return TwoIntDecimal.NaN;
        }
        if (TwoIntDecimal.IsZero(dec))
        {
            return dec;
        }

        /* Far from zero both halves overflow while their ratio has long since settled on one. */
        if (TwoIntDecimal.Abs(dec) >= TANH_SATURATION_POINT)
        {
            return TwoIntDecimal.Sign(dec) < 0 ? -TwoIntDecimal.One : TwoIntDecimal.One;
        }

        return Sinh(dec, iterations) / Cosh(dec, iterations);
    }


    // Private methods.
    /* Primitives: a clamp, matching the one in TwoIntDecimal. */
    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
        {
            return min;
        }
        if (value > max)
        {
            return max;
        }
        return value;
    }

    /* Series. */
    /* sinh(x) for small x, where the difference of two exponentials would cancel. */
    private static TwoIntDecimal SinhSeries(TwoIntDecimal dec, int iterations)
    {
        int Steps = Clamp(iterations, MIN_SERIES_ITERATIONS, MAX_SERIES_ITERATIONS);
        TwoIntDecimal Squared = dec * dec;
        TwoIntDecimal Term = dec;
        TwoIntDecimal Sum = dec;

        for (int i = 1; i <= Steps; i++)
        {
            Term = (Term * Squared) / ((2 * i) * ((2 * i) + 1));
            Sum = Sum + Term;
        }
        return Sum;
    }
}
