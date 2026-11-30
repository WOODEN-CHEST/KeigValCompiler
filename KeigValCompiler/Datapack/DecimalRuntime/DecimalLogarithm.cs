using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Logarithms in base ten, e and two, and in a base given, as programs, each within one unit in the last
 * place, and exact where the exact result has nine digits, as log10(10^n) = n, log2(2^n) = n and
 * Log(8, 2) = 3; a base given divides two natural logarithms worked out to twelve digits. A value
 * x = m * 10^(e - 8) above 0 has
 *     log_b(x) = e log_b(10) + log_b(m / 10^8),   log_b(m / 10^8) = log_b(100 / R) + log_b(1 + u),
 * with the step R and the exact u = D / 10^10 of DecimalTables, and, writing L for log_b(e),
 *     log_b(1 + u) = L u - L u^2 / 2 + L (u^3 / 3 - u^4 / 4 + ... - u^8 / 8),
 * the next term, left out, being below 4.4e-12 of the whole. Below 1 the result is negative, and its magnitude
 * is worked out as (|e| - 1) log_b(10) + (log_b(10) - log_b(m / 10^8)), which keeps every digit of a result
 * near zero: just below 1, at R = 10, log_b(10) - log_b(100 / R) is 0 exactly, as log_b(100 / R) is just above
 * 1, at R = 100, and what is left is L u and the terms after it.
 *
 * The magnitude is summed in three ints, of units 10^k, 10^(k - 9) and 10^(k - 18), k being the base's unit
 * offset, which LogarithmBase describes. P = L |u| and Q = L u^2 / 2 = P |u| / 2 are worked out exactly from
 * limbs, down to the lowest int's unit. The rest, which is the series after them, the table's residual and what
 * is left of P and Q, comes to at most about a thousandth of the result. It is added in as a float, to the
 * nearest unit of the lowest int, before the result's digits are counted, so that rounding the sum to nine
 * digits decides alone. For Log with a base, whose two logarithms divide, so that each has to be right to more
 * than its own nine digits, C = L |u|^3 / 3 = Q |u| 2/3 is worked out from limbs too, and the rest comes to at
 * most about 3 * 10^-5 of the result. */
internal static class DecimalLogarithm
{
    // Static fields.
    /* The slope of the natural logarithm, log_e(e) = 1 in units of 10^-8, which needs no product. */
    private const int UNIT_SLOPE = 100_000_000;

    /* The three bases. The test project checks the slopes and scales against their definitions. */
    internal static readonly LogarithmBase BASE_TEN = new("log10", 0, DecimalTables.LOG10_STEPS,
        DecimalTables.LOG10_STEP_RESIDUALS, 434_294_481, 0.090325184f, 4.342945E+17f);
    internal static readonly LogarithmBase BASE_E = new("log", 1, DecimalTables.LN_STEPS,
        DecimalTables.LN_STEP_RESIDUALS, UNIT_SLOPE, 0f, 1E+17f);
    internal static readonly LogarithmBase BASE_TWO = new("log2", 1, DecimalTables.LOG2_STEPS,
        DecimalTables.LOG2_STEP_RESIDUALS, 144_269_504, 0.008889634f, 1.442695E+17f);

    /* The series' coefficients, 1/k from u^3 to u^8. */
    internal static readonly IReadOnlyList<float> SERIES_COEFFICIENTS = new float[]
    {
        1f / 3f, 1f / 4f, 1f / 5f, 1f / 6f, 1f / 7f, 1f / 8f
    };

    /* The step is worked out from m / 10, as round(10^9 / (m / 10)), and D = m R - 10^10 from m split at 10^5,
     * as ((m / 10^5) R - 10^5) 10^5 + (m % 10^5) R, so that nothing on the way leaves int. */
    private const int STEP_NUMERATOR = 1_000_000_000;
    private const int MANTISSA_SPLIT = 100_000;
    private const int REDUCED_HIGH = 100_000;

    /* SlopeHigh |D| = PH 10^9 + PL makes P, in the lowest int's units, PH 10^8 + PL / 10 and the slope's rest,
     * of which PH / 10 goes to the middle int. */
    private const int SLOPE_SPLIT = 10;
    private const int SLOPE_LOW_UNIT = 100_000_000;
    private const float TENTH = 0.1f;

    /* Q = P |D| / (2 * 10^10): PH |D| = QH 10^9 + QL makes it QH 5 * 10^6 + QL / 200, of which QH / 200 goes to
     * the middle int, and PL |D| / (2 * 10^11). */
    private const int SQUARE_SPLIT = 200;
    private const int SQUARE_LOW_UNIT = 5_000_000;
    private const float SQUARE_REST_SCALE = 0.005f;
    private const float SQUARE_CROSS_SCALE = 5E-12f;

    /* C = Q |D| / (1.5 * 10^10): QH |D| = CH 10^9 + CL makes it (CH 10^9 + CL) / 3000, of which the nearest
     * whole number to CH / 3000 goes to the middle int and the rest, at most about 5 * 10^8 in size, to the
     * lowest in float, with Q's own rest times |D| / (1.5 * 10^10). */
    private const int CUBE_SPLIT = 3_000;
    private const float CUBE_REST_DIVISOR = CUBE_SPLIT;
    private const float CUBE_CROSS_SCALE = 6.6666667E-11f;

    /* u = D * 10^-10, and |u| / 2. */
    private const float REDUCED_UNIT = 1E-10f;
    private const float HALF_REDUCED_UNIT = 5E-11f;

    /* A float in the lowest int's units, split into the middle int's units and what is left. */
    private const float LOW_UNITS_PER_MIDDLE = 1E+09f;
    private const float MIDDLE_UNITS_PER_LOW = 1E-09f;
    private const float HALF = 0.5f;
    private const float NEGATIVE_ONE = -1f;

    /* For e and two, the whole part times log_b(10)'s float rest is split at 10^4: the low part goes in with
     * the other floats, and the high part, which only matters once the result is past 2 * 10^4, straight to
     * the middle int, whose units its 10^4 * 10^-9 takes it to. */
    private const int WHOLE_SPLIT = 10_000;
    private const float WHOLE_SPLIT_SCALE = 1E-05f;

    /* The lowest int holds the eighteenth place below the highest int's unit, and the result's last digit is at
     * the place Scale gives, from which the result's exponent is Scale + k - (18 - 8). */
    private const int TOTAL_PLACES = 2 * MANTISSA_DIGIT_COUNT;
    private const int RESULT_EXPONENT_OFFSET = MANTISSA_EXPONENT - TOTAL_PLACES;
    private const int HALF_DIGIT = 5;

    /* Log with a base keeps each logarithm to twelve digits: a mantissa of nine, cut off, and the fraction of
     * its last digit below it in thousandths, as is the correction to the quotient. Where the last of the nine
     * digits is below the thousandth place of the lowest int, the fraction is worked out from D: there the
     * value is within 10^-6 of 1, u is x - 1 exactly, ln(x) = u (1 - u/2 + u^2/3), with the next term below
     * 10^-18 of it, and |u| in the lowest int's units is |D| * 10^7. */
    private const float THOUSANDS = 1000f;
    private const float THOUSANDTH = 0.001f;
    private const int LEAST_SUM_PLACES = 3;
    private const int REDUCED_LOW_PLACES = 7;
    private const float NEGATIVE_HALF = -0.5f;
    private const float THIRD = 1f / 3f;


    // Internal static methods.
    /* log10(value): 13 commands. */
    internal static ProviderProgram Log10Program(DecimalOperand value, DecimalRegisters result) =>
        BuildLogarithm(BASE_TEN, value, result);

    /* ln(value): 12 commands. */
    internal static ProviderProgram LogProgram(DecimalOperand value, DecimalRegisters result) =>
        BuildLogarithm(BASE_E, value, result);

    /* log2(value): 14 commands. */
    internal static ProviderProgram Log2Program(DecimalOperand value, DecimalRegisters result) =>
        BuildLogarithm(BASE_TWO, value, result);

    /* log_base(value) = ln(value) / ln(base): 33 commands. Each natural logarithm is worked out as for Log but
     * with C exact too, within about 1.2 * 10^-11 of itself, and kept to twelve digits;
     * DecimalBlocks.BuildQuotient divides them: their mantissas' quotient comes exactly from long division, and
     * the remainder and both fractions correct it in float, a term of at most about 10^4 in thousandths of its
     * last digit, so that the result is within one unit. The special values are what the quotient of the two
     * logarithms would give, as Divide gives it: NaN for an operand which is NaN or negative, for zero or
     * Infinity both ways, and for 1 both ways; an infinity where the value is zero or Infinity, or the base 1;
     * and zero where the base is zero or Infinity, or the value 1. */
    internal static ProviderProgram LogWithBaseProgram(DecimalOperand value, DecimalOperand numberBase,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(numberBase, nameof(numberBase));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        List<ProgramStep> Steps = new();
        (IntProvider ValueMantissa, IntProvider ValueFraction, IntProvider ValuePlaces) =
            BuildTwelveDigits(value, "x", Steps);
        (IntProvider BaseMantissa, IntProvider BaseFraction, IntProvider BasePlaces) =
            BuildTwelveDigits(numberBase, "y", Steps);

        /* A logarithm of 0 leaves no mantissa, and its quotient is a special result; the guards keep the
         * arithmetic from failing on it. */
        IntProvider Divisor = Max(BaseMantissa, MIN_MANTISSA);
        FloatProvider ValueShare = FloatDiv(FloatMul(FromInt(ValueFraction), THOUSANDTH),
            FromInt(Max(ValueMantissa, MIN_MANTISSA)));
        FloatProvider BaseShare = FloatDiv(FloatMul(FromInt(BaseFraction), THOUSANDTH), FromInt(Divisor));
        /* Each logarithm's exponent is its place - 9, so the quotient's is the places' difference. */
        (IntProvider Magnitude, IntProvider Exponent) = BuildQuotient(ValueMantissa, ValueShare, Divisor,
            BaseShare, Sub(ValuePlaces, BasePlaces), "t", Steps);

        IntProvider ResultSign = Mul(GetSign(value), GetSign(numberBase));
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsUndefined(value), IsUndefined(numberBase),
                AllOf(IsInfinite(value), IsInfinite(numberBase)), AllOf(IsOne(value), IsOne(numberBase)))),
            ReturnInfinity(IsInfinite(value), ResultSign),
            ReturnZero(IsInfinite(numberBase)),
            ReturnInfinity(IsOne(numberBase), ResultSign),
            ReturnZero(IsOne(value))
        }, ResultSign, Magnitude, Exponent, result));
        return new("log with a base", Steps);
    }


    /* The two steps which reduce a mantissa m of nine digits, which stands for m / 10^8: the table's index, the
     * step R less the first step, to INDEX, and D = m R - 10^10, which u = D / 10^10 is, to the register given,
     * which is read and returned. */
    internal static IntProvider BuildReduction(IntProvider mantissa, Register difference,
        List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(mantissa, nameof(mantissa));
        ArgumentNullException.ThrowIfNull(difference, nameof(difference));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        IntProvider Tenth = Div(mantissa, 10);
        steps.Add(Assign(DecimalTables.INDEX, Sub(Div(Add(STEP_NUMERATOR, Div(Tenth, 2)), Tenth),
            DecimalTables.LOGARITHM_FIRST_STEP)));
        IntProvider Step = Add(Score(DecimalTables.INDEX), DecimalTables.LOGARITHM_FIRST_STEP);
        steps.Add(Assign(difference, Add(Mul(Sub(Mul(Div(mantissa, MANTISSA_SPLIT), Step), REDUCED_HIGH),
            MANTISSA_SPLIT), Mul(Mod(mantissa, MANTISSA_SPLIT), Step))));
        return Score(difference);
    }

    /* The steps which sum the magnitude of a value's logarithm in three ints, in the registers named after the
     * prefix given, and those ints. For base ten the magnitude was at most 6.4 * 10^-12 off where it is most,
     * near 0.952, where |u| is largest, and 3.6 * 10^-13 where isCubeExact holds, which sums C exactly too, at
     * the cost of a command and about 230 nodes; for base e then, 6.9 * 10^-13, 1.2 * 10^-11 of itself. The
     * table's index is assigned first and read last by the middle int's step. A negative mantissa is read as
     * the smallest one, so a caller wanting the logarithm of a magnitude passes the magnitude. */
    internal static LogarithmSum BuildSum(LogarithmBase logBase, DecimalOperand value, bool isCubeExact,
        string prefix, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(logBase, nameof(logBase));
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(prefix, nameof(prefix));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        Register Difference = new(prefix + ".d");
        Register Whole = new(prefix + ".w");
        Register SquareHigh = new(prefix + ".qh");
        Register LargeHigh = new(prefix + ".q");
        Register LowSum = new(prefix + ".c");
        Register MiddleSum = new(prefix + ".b");
        Register HighSum = new(prefix + ".a");
        bool IsWholeExact = logBase.UnitOffset == 0;

        /* Kept to a mantissa of nine digits and an exponent of the usable range, so that a special value cannot
         * make the arithmetic fail. */
        IntProvider Mantissa = Min(Max(value.Mantissa, MIN_MANTISSA), MAX_MANTISSA);
        IntProvider Exponent = Min(Max(value.Exponent, MIN_EXPONENT), MAX_EXPONENT);
        ProviderPredicate IsBelowOne = IsBelow(value.Exponent, 0);
        IntProvider ResultSign = If(IsBelowOne, -1, 1);
        /* How many whole log_b(10) the magnitude holds: e, or |e| - 1 below 1. */
        IntProvider WholeCount = If(IsBelowOne, Sub(-1, Exponent), Exponent);

        IntProvider D = BuildReduction(Mantissa, Difference, steps);
        IntProvider Magnitude = Abs(D);
        /* The sign P takes in the magnitude: u's, turned over below 1. */
        IntProvider Direction = Mul(ResultSign, Sign(D));
        if (!IsWholeExact)
        {
            /* Kept, since the product with log_b(10) reads each of its limbs three times. */
            steps.Add(Assign(Whole, WholeCount));
            WholeCount = Score(Whole);
        }

        (IntProvider SlopeHigh, IntProvider SlopeLow) = GetSlopeProduct(logBase, Magnitude, prefix, steps);
        LimbProduct Square = Product(SlopeHigh, Magnitude);
        steps.Add(Assign(SquareHigh, Square.High));
        IntProvider QH = Score(SquareHigh);

        /* The exact parts of P and Q below the middle int, which may reach past it either way. */
        IntProvider ExactLow = Sub(Mul(Direction, Add(Mul(Mod(SlopeHigh, SLOPE_SPLIT), SLOPE_LOW_UNIT),
            Div(SlopeLow, SLOPE_SPLIT))), Mul(ResultSign, Mul(Mod(QH, SQUARE_SPLIT), SQUARE_LOW_UNIT)));

        /* What is left of P and Q below the lowest unit, with the slope's rest, at most 5.4 * 10^7 units: P's
         * rest, which Q holds too, times |u| / 2, and Q's own rest. */
        FloatProvider LinearRest = FloatAdd(FloatMul(FromInt(Mod(SlopeLow, SLOPE_SPLIT)), TENTH),
            FloatMul(FromInt(Magnitude), logBase.SlopeRest));
        FloatProvider SquareRest = FloatAdd(FloatMul(FromInt(Square.Low), SQUARE_REST_SCALE),
            FloatMul(FromInt(SlopeLow), FromInt(Magnitude), SQUARE_CROSS_SCALE));
        FloatProvider LinearPart = FloatMul(LinearRest, FloatSub(FromInt(Direction),
            FloatMul(FromInt(ResultSign), FromInt(Magnitude), HALF_REDUCED_UNIT)));
        FloatProvider Small = FloatSub(LinearPart, FloatMul(FromInt(ResultSign), SquareRest));
        IntProvider? CubeMiddle = null;
        if (isCubeExact)
        {
            /* C with P's sign, its rest at most about 5 * 10^8 units, and Q's rest, which C holds too, times
             * |D| / (1.5 * 10^10), so that the lowest int's sum below stays within -1.06 * 10^9 and
             * 2.06 * 10^9. CH is kept, since the middle int and the rest each read it. */
            Register CubeHigh = new(prefix + ".ch");
            LimbProduct Cube = Product(QH, Magnitude);
            steps.Add(Assign(CubeHigh, Cube.High));
            IntProvider CH = Score(CubeHigh);
            CubeMiddle = Div(Add(CH, CUBE_SPLIT / 2), CUBE_SPLIT);
            FloatProvider CubeRest = FloatDiv(FloatAdd(FloatMul(FromInt(Sub(CH, Mul(CubeMiddle, CUBE_SPLIT))),
                LOW_UNITS_PER_MIDDLE), FromInt(Cube.Low)), CUBE_REST_DIVISOR);
            Small = FloatAdd(LinearPart, FloatMul(SquareRest, FloatSub(FloatMul(FromInt(Direction),
                FromInt(Magnitude), CUBE_CROSS_SCALE), FromInt(ResultSign))),
                FloatMul(FromInt(Direction), CubeRest));
        }

        /* The terms which may be large: the series, the table's residual, from which log_b(10)'s own is taken
         * first below 1, so that at R = 10 the two cancel exactly, and for e and two the low part of the whole
         * part's product with log_b(10)'s rest. They are split at the middle int's unit, to the nearest, which
         * leaves at most half of it for the lowest int. */
        FloatProvider TableRest = FloatIf(IsBelowOne, FloatSub(logBase.ScaleRest,
            FloatLookup(logBase.StepResiduals)), FloatLookup(logBase.StepResiduals));
        List<FloatProvider> LargeTerms = new()
        {
            FloatMul(FromInt(ResultSign), logBase.SeriesScale, BuildSeries(FloatMul(FromInt(D), REDUCED_UNIT),
                isCubeExact)),
            TableRest
        };
        if (!IsWholeExact)
        {
            LargeTerms.Add(FloatMul(FromInt(Mod(WholeCount, WHOLE_SPLIT)), logBase.ScaleRest));
        }
        /* The middle int's part is kept, since the two commands after this one read it. */
        FloatProvider Large = FloatAdd(LargeTerms.ToArray());
        steps.Add(Assign(LargeHigh,
            FromFloat(FloatFloor(FloatAdd(FloatMul(Large, MIDDLE_UNITS_PER_LOW), HALF)))));
        FloatProvider LargeLow = FloatSub(Large, FloatMul(FromInt(Score(LargeHigh)), LOW_UNITS_PER_MIDDLE));
        steps.Add(Assign(LowSum, Add(FloorMod(ExactLow, MANTISSA_LIMIT),
            FromFloat(FloatFloor(FloatAdd(Small, LargeLow, HALF))))));

        /* The middle int, with everything carried into it. */
        List<IntProvider> MiddleTerms = new()
        {
            If(IsBelowOne, Sub(logBase.ScaleHigh, Lookup(logBase.Steps)), Lookup(logBase.Steps)),
            Mul(Direction, Div(SlopeHigh, SLOPE_SPLIT)), Negate(Mul(ResultSign, Div(QH, SQUARE_SPLIT))),
            FloorDiv(ExactLow, MANTISSA_LIMIT), Score(LargeHigh), FloorDiv(Score(LowSum), MANTISSA_LIMIT)
        };
        if (CubeMiddle != null)
        {
            MiddleTerms.Add(Mul(Direction, CubeMiddle));
        }
        IntProvider WholeHigh = WholeCount;
        if (!IsWholeExact)
        {
            LimbProduct WholeProduct = Product(WholeCount, logBase.ScaleHigh);
            WholeHigh = WholeProduct.High;
            MiddleTerms.Add(WholeProduct.Low);
            MiddleTerms.Add(FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(Div(WholeCount, WHOLE_SPLIT)),
                logBase.ScaleRest, WHOLE_SPLIT_SCALE), HALF))));
        }
        steps.Add(Assign(MiddleSum, Add(MiddleTerms.ToArray())));
        steps.Add(Assign(HighSum, Add(WholeHigh, FloorDiv(Score(MiddleSum), MANTISSA_LIMIT))));
        return new(Score(HighSum), FloorMod(Score(MiddleSum), MANTISSA_LIMIT),
            FloorMod(Score(LowSum), MANTISSA_LIMIT), D);
    }


    // Private static methods.
    /* The logarithm in the base given. NaN and the negative values, -Infinity among them, give NaN, zero gives
     * -Infinity and Infinity gives Infinity. */
    private static ProviderProgram BuildLogarithm(LogarithmBase logBase, DecimalOperand value,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Scale = new("t.j");
        Register RoundedMagnitude = new("t.mr");
        List<ProgramStep> Steps = new();
        LogarithmSum Sum = BuildSum(logBase, value, false, "t", Steps);
        Steps.Add(Assign(Scale, BuildScale(Sum)));
        IntProvider Places = Score(Scale);

        /* The sum rounded to nine digits at that place, half up, which for a magnitude is half away from
         * zero. */
        IntProvider HighPlaces = Sub(Places, MANTISSA_DIGIT_COUNT);
        IntProvider FromHigh = Add(Mul(Sum.High, Pow(10, Sub(TOTAL_PLACES, Places))),
            Div(Sum.Middle, Pow(10, HighPlaces)), OneIf(IsAtLeast(Mod(Sum.Middle, Pow(10, HighPlaces)),
                Mul(HALF_DIGIT, Pow(10, Sub(HighPlaces, 1))))));
        IntProvider FromMiddle = Add(Sum.Middle, OneIf(IsAtLeast(Sum.Low, MANTISSA_LIMIT / 2)));
        IntProvider FromLow = Add(Mul(Sum.Middle, Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places))),
            Div(Sum.Low, Pow(10, Places)),
            OneIf(IsAtLeast(Mul(Mod(Sum.Low, Pow(10, Places)), 2), Pow(10, Places))));
        Steps.Add(Assign(RoundedMagnitude, If(IsAbove(Places, MANTISSA_DIGIT_COUNT), FromHigh,
            If(IsEqual(Places, MANTISSA_DIGIT_COUNT), FromMiddle, FromLow))));

        IntProvider ResultExponent = Add(Places, logBase.UnitOffset + RESULT_EXPONENT_OFFSET);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(IsUndefined(value)),
            ReturnInfinity(IsZero(value), -1),
            ReturnInfinity(IsInfinity(value), 1)
        }, If(IsBelow(value.Exponent, 0), -1, 1), Score(RoundedMagnitude), ResultExponent, result));
        return new(logBase.Name, Steps);
    }

    /* The place of the last of nine digits of a sum, as a power of ten of the lowest int's unit: nine more than
     * the highest int's digits, or the middle int's digits, or none below the middle int's unit. */
    private static IntProvider BuildScale(LogarithmSum sum)
    {
        return If(IsAtLeast(sum.High, 1), ByDigits(sum.High, Digits => MANTISSA_DIGIT_COUNT + Digits),
            If(IsAtLeast(sum.Middle, 1), ByDigits(sum.Middle, Digits => Digits), 0));
    }

    /* A value's natural logarithm to twelve digits: the steps which work out its mantissa M, nine digits cut
     * off, the fraction of M's last digit below it, in thousandths, and the place of M's last digit, in
     * registers named after the prefix given, and those three. */
    private static (IntProvider Mantissa, IntProvider Fraction, IntProvider Places) BuildTwelveDigits(
        DecimalOperand value, string prefix, List<ProgramStep> steps)
    {
        Register Scale = new(prefix + ".j");
        Register Mantissa = new(prefix + ".m");
        Register Fraction = new(prefix + ".f");
        LogarithmSum Sum = BuildSum(BASE_E, value, true, prefix, steps);
        steps.Add(Assign(Scale, BuildScale(Sum)));
        IntProvider Places = Score(Scale);

        IntProvider HighPlaces = Sub(Places, MANTISSA_DIGIT_COUNT);
        ProviderPredicate IsInHigh = IsAbove(Places, MANTISSA_DIGIT_COUNT);
        steps.Add(Assign(Mantissa, If(IsInHigh,
            Add(Mul(Sum.High, Pow(10, Sub(TOTAL_PLACES, Places))), Div(Sum.Middle, Pow(10, HighPlaces))),
            Add(Mul(Sum.Middle, Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places))), Div(Sum.Low, Pow(10, Places))))));
        IntProvider M = Score(Mantissa);

        /* The digits below M's, or, below the lowest int's thousandths,
         * |D| 10^(7 - j) (1 - u/2 + u^2/3) - M. */
        FloatProvider U = FloatMul(FromInt(Sum.Difference), REDUCED_UNIT);
        IntProvider Reduced = Mul(Abs(Sum.Difference), Pow(10, Sub(REDUCED_LOW_PLACES, Places)));
        FloatProvider Below = FloatIf(IsInHigh, FloatAdd(FloatDiv(FromInt(Mod(Sum.Middle, Pow(10, HighPlaces))),
            FromInt(Pow(10, HighPlaces))), FloatMul(FloatDiv(FromInt(Sum.Low), FromInt(Pow(10, HighPlaces))),
            MIDDLE_UNITS_PER_LOW)),
            FloatIf(IsAtLeast(Places, LEAST_SUM_PLACES),
                FloatDiv(FromInt(Mod(Sum.Low, Pow(10, Places))), FromInt(Pow(10, Places))),
                FloatAdd(FromInt(Sub(Reduced, M)),
                    FloatMul(FromInt(Reduced), U, FloatAdd(NEGATIVE_HALF, FloatMul(U, THIRD))))));
        steps.Add(Assign(Fraction, FromFloat(FloatFloor(FloatAdd(FloatMul(Below, THOUSANDS), HALF)))));
        return (M, Score(Fraction), Places);
    }

    /* Classifying a logarithm's operand: NaN or negative, where it has none; zero or Infinity, where it is
     * infinite; 1, where it is 0; and its sign, which is the exponent's but for zero's -Infinity. */
    private static ProviderPredicate IsUndefined(DecimalOperand value) =>
        AnyOf(IsNaN(value), IsNegative(value));

    private static ProviderPredicate IsInfinite(DecimalOperand value) =>
        AnyOf(IsZero(value), IsInfinity(value));

    private static ProviderPredicate IsOne(DecimalOperand value) =>
        AllOf(IsEqual(value.Mantissa, MIN_MANTISSA), IsEqual(value.Exponent, 0));

    private static IntProvider GetSign(DecimalOperand value) =>
        If(AnyOf(IsZero(value), IsBelow(value.Exponent, 0)), -1, 1);

    /* PH and PL, SlopeHigh |D| = PH 10^9 + PL, kept for ten and two, since each is read several times; for e,
     * whose slope is 10^8, they are |D| / 10 and the digit left over, which need no product. */
    private static (IntProvider High, IntProvider Low) GetSlopeProduct(LogarithmBase logBase,
        IntProvider magnitude, string prefix, List<ProgramStep> steps)
    {
        if (logBase.SlopeHigh == UNIT_SLOPE)
        {
            return (Div(magnitude, SLOPE_SPLIT), Mul(Mod(magnitude, SLOPE_SPLIT), SLOPE_LOW_UNIT));
        }
        Register SlopeHigh = new(prefix + ".ph");
        Register SlopeLow = new(prefix + ".pl");
        LimbProduct Slope = Product(magnitude, logBase.SlopeHigh);
        steps.Add(Assign(SlopeHigh, Slope.High));
        steps.Add(Assign(SlopeLow, Slope.Low));
        return (Score(SlopeHigh), Score(SlopeLow));
    }

    /* ln(1 + u) - u + u^2 / 2 = u^3 / 3 - u^4 / 4 + ... - u^8 / 8, by Horner's rule, or less u^3 / 3 where the
     * cube is exact, -(u^4 / 4 - u^5 / 5 + ... + u^8 / 8). */
    private static FloatProvider BuildSeries(FloatProvider u, bool isCubeExact)
    {
        int FirstIndex = isCubeExact ? 1 : 0;
        FloatProvider Sum = SERIES_COEFFICIENTS[^1];
        for (int Index = SERIES_COEFFICIENTS.Count - 2; Index >= FirstIndex; Index--)
        {
            Sum = FloatSub(SERIES_COEFFICIENTS[Index], FloatMul(u, Sum));
        }
        return isCubeExact ? FloatMul(u, u, u, u, Sum, NEGATIVE_ONE) : FloatMul(u, u, u, Sum);
    }
}
