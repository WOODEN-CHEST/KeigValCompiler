using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Logarithms in base ten, e and two, as programs, each within one unit in the last place, and exact where the
 * exact result has nine digits, as log10(10^n) = n and log2(2^n) = n. A value x = m * 10^(e - 8) above 0 has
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
 * digits decides alone. */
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

    /* u = D * 10^-10, and |u| / 2. */
    private const float REDUCED_UNIT = 1E-10f;
    private const float HALF_REDUCED_UNIT = 5E-11f;

    /* A float in the lowest int's units, split into the middle int's units and what is left. */
    private const float LOW_UNITS_PER_MIDDLE = 1E+09f;
    private const float MIDDLE_UNITS_PER_LOW = 1E-09f;
    private const float HALF = 0.5f;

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


    // Private static methods.
    /* The logarithm in the base given. NaN and the negative values, -Infinity among them, give NaN, zero gives
     * -Infinity and Infinity gives Infinity. */
    private static ProviderProgram BuildLogarithm(LogarithmBase logBase, DecimalOperand value,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Difference = new("t.d");
        Register Whole = new("t.w");
        Register SquareHigh = new("t.qh");
        Register LargeHigh = new("t.q");
        Register LowSum = new("t.c");
        Register MiddleSum = new("t.b");
        Register HighSum = new("t.a");
        Register Scale = new("t.j");
        Register RoundedMagnitude = new("t.mr");
        bool IsWholeExact = logBase.UnitOffset == 0;

        /* Kept to a mantissa of nine digits and an exponent of the usable range, so that a special value cannot
         * make the arithmetic fail. */
        IntProvider Mantissa = Min(Max(value.Mantissa, MIN_MANTISSA), MAX_MANTISSA);
        IntProvider Exponent = Min(Max(value.Exponent, MIN_EXPONENT), MAX_EXPONENT);
        ProviderPredicate IsBelowOne = IsBelow(value.Exponent, 0);
        IntProvider ResultSign = If(IsBelowOne, -1, 1);
        /* How many whole log_b(10) the magnitude holds: e, or |e| - 1 below 1. */
        IntProvider WholeCount = If(IsBelowOne, Sub(-1, Exponent), Exponent);

        IntProvider Tenth = Div(Mantissa, 10);
        List<ProgramStep> Steps = new()
        {
            Assign(DecimalTables.INDEX, Sub(Div(Add(STEP_NUMERATOR, Div(Tenth, 2)), Tenth),
                DecimalTables.LOGARITHM_FIRST_STEP))
        };
        IntProvider Step = Add(Score(DecimalTables.INDEX), DecimalTables.LOGARITHM_FIRST_STEP);
        Steps.Add(Assign(Difference, Add(Mul(Sub(Mul(Div(Mantissa, MANTISSA_SPLIT), Step), REDUCED_HIGH),
            MANTISSA_SPLIT), Mul(Mod(Mantissa, MANTISSA_SPLIT), Step))));
        IntProvider D = Score(Difference);
        IntProvider Magnitude = Abs(D);
        /* The sign P takes in the magnitude: u's, turned over below 1. */
        IntProvider Direction = Mul(ResultSign, Sign(D));
        if (!IsWholeExact)
        {
            /* Kept, since the product with log_b(10) reads each of its limbs three times. */
            Steps.Add(Assign(Whole, WholeCount));
            WholeCount = Score(Whole);
        }

        (IntProvider SlopeHigh, IntProvider SlopeLow) = GetSlopeProduct(logBase, Magnitude, Steps);
        LimbProduct Square = Product(SlopeHigh, Magnitude);
        Steps.Add(Assign(SquareHigh, Square.High));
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
        FloatProvider Small = FloatSub(FloatMul(LinearRest, FloatSub(FromInt(Direction),
            FloatMul(FromInt(ResultSign), FromInt(Magnitude), HALF_REDUCED_UNIT))),
            FloatMul(FromInt(ResultSign), SquareRest));

        /* The terms which may be large: the series, the table's residual, from which log_b(10)'s own is taken
         * first below 1, so that at R = 10 the two cancel exactly, and for e and two the low part of the whole
         * part's product with log_b(10)'s rest. They are split at the middle int's unit, to the nearest, which
         * leaves at most half of it for the lowest int. */
        FloatProvider TableRest = FloatIf(IsBelowOne, FloatSub(logBase.ScaleRest,
            FloatLookup(logBase.StepResiduals)), FloatLookup(logBase.StepResiduals));
        List<FloatProvider> LargeTerms = new()
        {
            FloatMul(FromInt(ResultSign), logBase.SeriesScale, BuildSeries(FloatMul(FromInt(D), REDUCED_UNIT))),
            TableRest
        };
        if (!IsWholeExact)
        {
            LargeTerms.Add(FloatMul(FromInt(Mod(WholeCount, WHOLE_SPLIT)), logBase.ScaleRest));
        }
        /* The middle int's part is kept, since the two commands after this one read it. */
        FloatProvider Large = FloatAdd(LargeTerms.ToArray());
        Steps.Add(Assign(LargeHigh,
            FromFloat(FloatFloor(FloatAdd(FloatMul(Large, MIDDLE_UNITS_PER_LOW), HALF)))));
        FloatProvider LargeLow = FloatSub(Large, FloatMul(FromInt(Score(LargeHigh)), LOW_UNITS_PER_MIDDLE));
        Steps.Add(Assign(LowSum, Add(FloorMod(ExactLow, MANTISSA_LIMIT),
            FromFloat(FloatFloor(FloatAdd(Small, LargeLow, HALF))))));

        /* The middle int, with everything carried into it. */
        List<IntProvider> MiddleTerms = new()
        {
            If(IsBelowOne, Sub(logBase.ScaleHigh, Lookup(logBase.Steps)), Lookup(logBase.Steps)),
            Mul(Direction, Div(SlopeHigh, SLOPE_SPLIT)), Negate(Mul(ResultSign, Div(QH, SQUARE_SPLIT))),
            FloorDiv(ExactLow, MANTISSA_LIMIT), Score(LargeHigh), FloorDiv(Score(LowSum), MANTISSA_LIMIT)
        };
        IntProvider WholeHigh = WholeCount;
        if (!IsWholeExact)
        {
            LimbProduct WholeProduct = Product(WholeCount, logBase.ScaleHigh);
            WholeHigh = WholeProduct.High;
            MiddleTerms.Add(WholeProduct.Low);
            MiddleTerms.Add(FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(Div(WholeCount, WHOLE_SPLIT)),
                logBase.ScaleRest, WHOLE_SPLIT_SCALE), HALF))));
        }
        Steps.Add(Assign(MiddleSum, Add(MiddleTerms.ToArray())));
        Steps.Add(Assign(HighSum, Add(WholeHigh, FloorDiv(Score(MiddleSum), MANTISSA_LIMIT))));
        IntProvider High = Score(HighSum);
        IntProvider Middle = FloorMod(Score(MiddleSum), MANTISSA_LIMIT);
        IntProvider Low = FloorMod(Score(LowSum), MANTISSA_LIMIT);

        /* The place of the result's last digit, as a power of ten of the lowest int's unit: nine more than the
         * highest int's digits, or the middle int's digits, or none below the middle int's unit. */
        Steps.Add(Assign(Scale, If(IsAtLeast(High, 1),
            ByDigits(High, Digits => MANTISSA_DIGIT_COUNT + Digits),
            If(IsAtLeast(Middle, 1), ByDigits(Middle, Digits => Digits), 0))));
        IntProvider Places = Score(Scale);

        /* The sum rounded to nine digits at that place, half up, which for a magnitude is half away from
         * zero. */
        IntProvider HighPlaces = Sub(Places, MANTISSA_DIGIT_COUNT);
        IntProvider FromHigh = Add(Mul(High, Pow(10, Sub(TOTAL_PLACES, Places))),
            Div(Middle, Pow(10, HighPlaces)),
            OneIf(IsAtLeast(Mod(Middle, Pow(10, HighPlaces)), Mul(HALF_DIGIT, Pow(10, Sub(HighPlaces, 1))))));
        IntProvider FromMiddle = Add(Middle, OneIf(IsAtLeast(Low, MANTISSA_LIMIT / 2)));
        IntProvider FromLow = Add(Mul(Middle, Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places))),
            Div(Low, Pow(10, Places)), OneIf(IsAtLeast(Mul(Mod(Low, Pow(10, Places)), 2), Pow(10, Places))));
        Steps.Add(Assign(RoundedMagnitude, If(IsAbove(Places, MANTISSA_DIGIT_COUNT), FromHigh,
            If(IsEqual(Places, MANTISSA_DIGIT_COUNT), FromMiddle, FromLow))));

        IntProvider ResultExponent = Add(Places, logBase.UnitOffset + RESULT_EXPONENT_OFFSET);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(value), IsNegative(value))),
            ReturnInfinity(IsZero(value), -1),
            ReturnInfinity(IsInfinity(value), 1)
        }, ResultSign, Score(RoundedMagnitude), ResultExponent, result));
        return new(logBase.Name, Steps);
    }

    /* PH and PL, SlopeHigh |D| = PH 10^9 + PL, kept for ten and two, since each is read several times; for e,
     * whose slope is 10^8, they are |D| / 10 and the digit left over, which need no product. */
    private static (IntProvider High, IntProvider Low) GetSlopeProduct(LogarithmBase logBase,
        IntProvider magnitude, List<ProgramStep> steps)
    {
        if (logBase.SlopeHigh == UNIT_SLOPE)
        {
            return (Div(magnitude, SLOPE_SPLIT), Mul(Mod(magnitude, SLOPE_SPLIT), SLOPE_LOW_UNIT));
        }
        Register SlopeHigh = new("t.ph");
        Register SlopeLow = new("t.pl");
        LimbProduct Slope = Product(magnitude, logBase.SlopeHigh);
        steps.Add(Assign(SlopeHigh, Slope.High));
        steps.Add(Assign(SlopeLow, Slope.Low));
        return (Score(SlopeHigh), Score(SlopeLow));
    }

    /* ln(1 + u) - u + u^2 / 2 = u^3 / 3 - u^4 / 4 + ... - u^8 / 8, by Horner's rule. */
    private static FloatProvider BuildSeries(FloatProvider u)
    {
        FloatProvider Sum = SERIES_COEFFICIENTS[^1];
        for (int Index = SERIES_COEFFICIENTS.Count - 2; Index >= 0; Index--)
        {
            Sum = FloatSub(SERIES_COEFFICIENTS[Index], FloatMul(u, Sum));
        }
        return FloatMul(u, u, u, Sum);
    }
}
