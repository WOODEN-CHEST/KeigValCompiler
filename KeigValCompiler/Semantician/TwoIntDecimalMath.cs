namespace KeigValCompiler.Semantician;

/* The mathematical functions over TwoIntDecimal.
 *
 * TwoIntDecimal itself holds the number and the operations which are exact or correctly rounded: the
 * four arithmetic operators, the remainder, comparison and the rounding family, each a decimal
 * program. Sqrt here is one too, and rounds correctly. Every other function is a program as well, each
 * within one unit in the last place and exact where its exact result has nine digits: Cbrt, NthRoot, Pow,
 * Exp10, Exp, the logarithms, and the trigonometric and hyperbolic functions and the inverse trigonometric
 * ones. DegToRad and RadToDeg are a multiplication.
 *
 * As in TwoIntDecimal, nothing here throws. Undefined results are NaN and out-of-range results are
 * an infinity or zero. */
internal static class TwoIntDecimalMath
{
    // Private static fields.
    /* Constants. */
    private static readonly TwoIntDecimal DEGREES_TO_RADIANS = TwoIntDecimal.FromComponents(174_532_925, -2);
    private static readonly TwoIntDecimal RADIANS_TO_DEGREES = TwoIntDecimal.FromComponents(572_957_795, 1);

    /* The degrees whose roots are worked out by another operation. */
    private const int SQUARE_DEGREE = 2;
    private const int CUBE_DEGREE = 3;
    private const int RECIPROCAL_DEGREE = -1;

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

    /* Hyperbolic functions. Sinh, Cosh and Tanh are each within one unit in the last place, and exact at 0, by
     * the programs in DecimalHyperbolic, which reduce the value by a ln 10 of twenty-seven digits and work the
     * result out from a table of e^(j/8) / 2 and e^(-j/8) / 2 and a short series, and need no iterations. NaN
     * gives NaN; an infinity, or a result past every exponent, gives an infinity for Sinh and Cosh; and Tanh is
     * 1 of the value's sign from 13 on. */
    internal static TwoIntDecimal Sinh(TwoIntDecimal dec) => TwoIntDecimalPrograms.Sinh(dec);

    internal static TwoIntDecimal Cosh(TwoIntDecimal dec) => TwoIntDecimalPrograms.Cosh(dec);

    internal static TwoIntDecimal Tanh(TwoIntDecimal dec) => TwoIntDecimalPrograms.Tanh(dec);
}
