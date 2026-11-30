using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Sinh, Cosh and Tanh as programs, each within one unit in the last place, and exact at 0. The magnitude x is
 * reduced by n whole ln 10s, exactly, to r = x - n ln 10: n is the nearest whole number to x log10(e) less 1,
 * or 0 where that is below 1, so that r lies from 0 to about 3.45, and
 *     sinh x = 10^n (e^r / 2 - 10^(-2n) e^-r / 2)   and   cosh x = 10^n (e^r / 2 + 10^(-2n) e^-r / 2).
 * With r as j steps of 1/8 and h, of at most 1/16, and E and F e^(j/8) / 2 and e^(-j/8) / 2 from the tables,
 * each to eighteen digits of its scale, 10^s,
 *     sinh x = 10^(n + s) (A cosh h + B sinh h),   A = E - F',   B = E + F',   F' = 10^(-2n) F,
 * and cosh x is the same with A and B swapped. DecimalTrigonometry's core sums A cosh h + B sinh h as it sums
 * A cos h + B sin h, with the hyperbolic series' signs; at 0 steps the sine is h itself, kept to 10^-27, so
 * that a result near 0 keeps every digit. Tanh x is the sine over the cosine, divided by
 * DecimalBlocks.BuildQuotient as Tan divides, and 1 from 13 on, where 1 - tanh x is at most 1.03 * 10^-11, far
 * below half a unit. */
internal static class DecimalHyperbolic
{
    // Static fields.
    /* ln 10 = 2.302585092 994045684 017991454 684..., as its whole part, two ints of nine digits after the
     * point and the rest in units of the last of them, as a float: n ln 10 for n up to 1.1 * 10^9 is then off
     * by less than 3 * 10^-18, and so is r, which moves the result by that much of itself. The test project
     * checks them. */
    internal const int LN_10_WHOLE = 2;
    internal const int LN_10_FIRST = 302_585_092;
    internal const int LN_10_SECOND = 994_045_684;
    internal const float LN_10_REST = 0.017991455f;

    /* log10(e) to thirteen digits, DecimalExponential's first nine after the point and the next four, rounded,
     * from which n comes: m log10(e) 10^9 is worked out to within about 6 * 10^4 of its last unit, so that n is
     * the nearest whole number but within about 6 * 10^-4 of halfway, where r may lie up to 1.4 * 10^-3 past
     * the ends of its range, which the tables reach 0.05 past. The test project checks it. */
    internal const int LOG10_E_SECOND = 9_033;
    private const int LOG10_E_SECOND_SCALE = 10_000;

    /* The magnitudes worked out, from 10^-5 to 2.31 * 10^9: below 10^-5 a value is its own sinh and tanh, and
     * its cosh is 1, to the nearest decimal of nine digits, the next terms being below 0.04 of a unit; past
     * 2.31 * 10^9, of the exponent 9, e^x / 2 is past every exponent, and up to it n stays below 2^30, which
     * Product takes. */
    private const int LOWEST_EXPONENT = -5;
    private const int HIGHEST_EXPONENT = MANTISSA_DIGIT_COUNT;
    private const int LARGEST_MANTISSA = 231_000_000;

    /* From 13 on tanh x is 1 to the nearest decimal. */
    private const int TANGENT_SATURATION_EXPONENT = 1;
    private const int TANGENT_SATURATION_MANTISSA = 130_000_000;

    /* A step of the tables, 1/8, and half of it, in units of 10^-9. */
    private const int STEP = MANTISSA_LIMIT / DecimalTables.HYPERBOLIC_STEPS;
    private const int HALF_STEP = STEP / 2;

    /* n's rounding: at an exponent of nine x is ten times its mantissa, at eight the mantissa itself, and below
     * that a mantissa with places after the point. */
    private const int TENTH_OF_UNIT = MANTISSA_LIMIT / 10;
    private const int HALF_DIGIT = 5;
    private const int HALF_UNIT = MANTISSA_LIMIT / 2;
    private const int THREE_HALF_UNITS = 3 * HALF_UNIT;

    /* Fewer than this many ln 10s, as any magnitude below about 23,000 takes, go to ProductBySmall. */
    private const int FEW_STEPS = 10_000;

    private const float HALF = 0.5f;

    /* A sum's digit count, in units of 10^-27, for an int in units of 10^-9 from 10^7 up, of 8, 9 or 10 digits;
     * the cosh sum is at least 0.094 of its scale. */
    private const int EIGHT_DIGIT_SUM = 2 * MANTISSA_DIGIT_COUNT + 8;
    private const int TEN_DIGIT_SUM = EIGHT_DIGIT_SUM + 2;
    private const float TENTH = 0.1f;
    private const float PER_TEN_UNITS = 1E-10f;


    // Internal static methods.
    /* sinh(value): NaN for NaN, an infinity of the value's sign past 2.31 * 10^9 in size and wherever the
     * result is past every exponent, and the value itself at 0 and below 10^-5. */
    internal static ProviderProgram SinhProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        return BuildSineOrCosine(value, false, result);
    }

    /* cosh(value): NaN for NaN, +Infinity past 2.31 * 10^9 in size and wherever the result is past every
     * exponent, and 1 at 0 and below 10^-5. */
    internal static ProviderProgram CoshProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        return BuildSineOrCosine(value, true, result);
    }

    /* tanh(value): NaN for NaN, 1 of the value's sign from 13 on in size, and the value itself at 0 and below
     * 10^-5. */
    internal static ProviderProgram TanhProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Numerator = new("q.n");
        Register Divisor = new("q.d");
        Register SineDigits = new("s.p");
        List<ProgramStep> Steps = new();
        HyperbolicParts Parts = BuildParts(value, Steps);

        /* The sine and the cosine, each as its first nine digits and the rest in units of the last of them. */
        IntProvider[] SineSum = DecimalTrigonometry.BuildCore(Parts.Lower, Parts.LowerLow, Parts.Upper,
            Parts.UpperLow, Parts.Remainder, Parts.HalfSquare, IsEqual(Parts.TableSteps, 0), true, "s", Steps);
        IntProvider[] CosineSum = DecimalTrigonometry.BuildCore(Parts.Upper, Parts.UpperLow, Parts.Lower,
            Parts.LowerLow, Parts.Remainder, Parts.HalfSquare, null, true, "c", Steps);
        IntProvider SineDigitCount = DecimalTrigonometry.BuildDigitCount(SineSum, SineDigits, Steps);
        IntProvider CosineDigitCount = Add(EIGHT_DIGIT_SUM, OneIf(IsAtLeast(CosineSum[0], MIN_MANTISSA)),
            OneIf(IsAtLeast(CosineSum[0], MANTISSA_LIMIT)));
        (IntProvider SineMantissa, FloatProvider SineFraction) = GetLeadingDigits(SineSum, SineDigitCount);
        (IntProvider CosineMantissa, FloatProvider CosineFraction) = GetLeadingDigits(CosineSum,
            CosineDigitCount);
        Steps.Add(Assign(Numerator, SineMantissa));
        Steps.Add(Assign(Divisor, CosineMantissa));
        IntProvider NumeratorMantissa = Score(Numerator);
        IntProvider DivisorMantissa = Score(Divisor);

        /* Both sums share the scale and n, so the quotient's exponent is their digit counts' difference. */
        (IntProvider Rounded, IntProvider Exponent) = BuildQuotient(NumeratorMantissa,
            FloatDiv(SineFraction, FromInt(NumeratorMantissa)), DivisorMantissa,
            FloatDiv(CosineFraction, FromInt(DivisorMantissa)), Sub(SineDigitCount, CosineDigitCount), "q",
            Steps);
        IntProvider ResultSign = If(IsNegative(value), -1, 1);
        ProviderPredicate IsSaturated = AnyOf(IsAbove(value.Exponent, TANGENT_SATURATION_EXPONENT),
            AllOf(IsEqual(value.Exponent, TANGENT_SATURATION_EXPONENT),
                IsAtLeast(Abs(value.Mantissa), TANGENT_SATURATION_MANTISSA)));
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(IsNaN(value)),
            new DecimalSpecialResult(IsSaturated, Mul(ResultSign, MIN_MANTISSA), 0),
            ReturnValue(AnyOf(IsZero(value), IsBelow(value.Exponent, LOWEST_EXPONENT)), value)
        }, ResultSign, Rounded, Exponent, result));
        return new("tanh", Steps);
    }


    // Private static methods.
    /* The sinh or the cosh of a value. */
    private static ProviderProgram BuildSineOrCosine(DecimalOperand value, bool isCosine,
        DecimalRegisters result)
    {
        List<ProgramStep> Steps = new();
        HyperbolicParts Parts = BuildParts(value, Steps);
        IntProvider[] Sum = isCosine
            ? DecimalTrigonometry.BuildCore(Parts.Upper, Parts.UpperLow, Parts.Lower, Parts.LowerLow,
                Parts.Remainder, Parts.HalfSquare, null, true, "s", Steps)
            : DecimalTrigonometry.BuildCore(Parts.Lower, Parts.LowerLow, Parts.Upper, Parts.UpperLow,
                Parts.Remainder, Parts.HalfSquare, IsEqual(Parts.TableSteps, 0), true, "s", Steps);
        (IntProvider Rounded, IntProvider Exponent) = DecimalTrigonometry.BuildRounding(Sum, Steps);

        IntProvider ResultSign = isCosine ? 1 : If(IsNegative(value), -1, 1);
        ProviderPredicate IsHuge = AnyOf(IsAbove(value.Exponent, HIGHEST_EXPONENT),
            AllOf(IsEqual(value.Exponent, HIGHEST_EXPONENT), IsAbove(Abs(value.Mantissa), LARGEST_MANTISSA)));
        ProviderPredicate IsNearZero = AnyOf(IsZero(value), IsBelow(value.Exponent, LOWEST_EXPONENT));
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(IsNaN(value)),
            ReturnInfinity(IsHuge, ResultSign),
            isCosine ? ReturnOne(IsNearZero) : ReturnValue(IsNearZero, value)
        }, ResultSign, Rounded, Add(Exponent, Parts.Scale, Parts.Tens), result));
        return new(isCosine ? "cosh" : "sinh", Steps);
    }

    /* The steps which reduce the value's magnitude and split r into the tables' steps and h, and the parts of
     * the core's two terms, A = E - F' and B = E + F', the lower and the upper. */
    private static HyperbolicParts BuildParts(DecimalOperand value, List<ProgramStep> steps)
    {
        Register MantissaMagnitude = new("h.m");
        Register Tens = new("h.n");
        Register SecondRest = new("h.r2");
        Register FirstRest = new("h.r1");
        Register Lower = new("s.a");
        Register Upper = new("s.b");
        IntProvider Exponent = Min(Max(value.Exponent, LOWEST_EXPONENT), HIGHEST_EXPONENT);
        IntProvider Places = Sub(MANTISSA_EXPONENT, Exponent);

        /* |m| is kept, since the product n comes from reads each of its limbs three times. */
        steps.Add(Assign(MantissaMagnitude, Min(Max(Abs(value.Mantissa), MIN_MANTISSA),
            If(IsAtLeast(value.Exponent, HIGHEST_EXPONENT), LARGEST_MANTISSA, MAX_MANTISSA))));
        IntProvider Mantissa = Score(MantissaMagnitude);

        /* x = m 10^-p for p from -1 to 13: its whole part, for p of 0 or more, and two ints after the point. */
        ProviderPredicate IsTens = IsBelow(Places, 0);
        ProviderPredicate IsOneIntOfFraction = IsAtMost(Places, MANTISSA_DIGIT_COUNT);
        IntProvider Whole = Div(Mantissa, Pow(10, Min(Max(Places, 0), MANTISSA_DIGIT_COUNT)));
        IntProvider FractionHigh = If(IsTens, 0, If(IsOneIntOfFraction,
            Mul(Mod(Mantissa, Pow(10, Places)), Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places))),
            Div(Mantissa, Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT)))));
        IntProvider FractionLow = If(IsOneIntOfFraction, 0, Mul(Mod(Mantissa,
            Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT))), Pow(10, Sub(2 * MANTISSA_DIGIT_COUNT, Places))));

        /* n = round(m log10(e) 10^-p) - 1, at least 0, from Q = H 10^9 + L, m log10(e) 10^9: 10 H + (L + 5 *
         * 10^7) div 10^8 at p = -1, H + (L + 5 * 10^8) div 10^9 at p = 0, and (H + 5 * 10^(p - 1) + L div 10^9)
         * div 10^p up to p = 8, all exact but for log10(e)'s own digits; and 0 from p = 9 on, below 1. */
        LimbProduct ByFirst = Product(Mantissa, DecimalExponential.LOG10_E_HIGH);
        IntProvider Low = Add(ByFirst.Low, Mul(Div(Mantissa, LOG10_E_SECOND_SCALE), LOG10_E_SECOND));
        IntProvider Nearest = If(IsTens, Add(Mul(ByFirst.High, 10), Div(Add(Low, TENTH_OF_UNIT / 2),
            TENTH_OF_UNIT)), If(IsEqual(Places, 0), Add(ByFirst.High, OneIf(IsAtLeast(Low, HALF_UNIT)),
            OneIf(IsAtLeast(Low, THREE_HALF_UNITS))), If(IsBelow(Places, MANTISSA_DIGIT_COUNT),
            Div(Add(ByFirst.High, Mul(HALF_DIGIT, Pow(10, Sub(Places, 1))), Div(Low, MANTISSA_LIMIT)),
            Pow(10, Places)), 0)));
        steps.Add(Assign(Tens, Max(Sub(Nearest, 1), 0)));
        IntProvider N = Score(Tens);

        /* n ln 10 = 2n + n l1 10^-9 + n l2 10^-18 + n l3 10^-18, each product's two parts going to the ints
         * they fall in and the rest's in float, and r = x - n ln 10 summed from the lowest int up; r's whole
         * part, from 0 to 3, is worked out apart, x's own being ten times m at p = -1, past an int. */
        LimbProduct ByLnFirst = ProductOfSteps(N, LN_10_FIRST);
        LimbProduct ByLnSecond = ProductOfSteps(N, LN_10_SECOND);
        steps.Add(Assign(SecondRest, Add(FractionLow, Negate(ByLnSecond.Low),
            Negate(FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(N), LN_10_REST), HALF)))))));
        steps.Add(Assign(FirstRest, Add(FractionHigh, Negate(ByLnFirst.Low), Negate(ByLnSecond.High),
            FloorDiv(Score(SecondRest), MANTISSA_LIMIT))));
        IntProvider WholeLessTwiceN = If(IsTens, Mul(Sub(Mul(Mantissa, 10 / LN_10_WHOLE), N), LN_10_WHOLE),
            Sub(Whole, Mul(N, LN_10_WHOLE)));
        IntProvider RestWhole = Add(WholeLessTwiceN, Negate(ByLnFirst.High),
            FloorDiv(Score(FirstRest), MANTISSA_LIMIT));
        IntProvider R1 = FloorMod(Score(FirstRest), MANTISSA_LIMIT);
        IntProvider R2 = FloorMod(Score(SecondRest), MANTISSA_LIMIT);

        /* j = round(8 r) and h = r - j/8; h's second int is r's, kept already, and its third is 0, x's digits
         * ending at 10^-13 where there are no ln 10s to take off. */
        IntProvider StepsInFraction = Div(Add(R1, HALF_STEP), STEP);
        steps.Add(Assign(DecimalTables.INDEX, Add(Mul(RestWhole, DecimalTables.HYPERBOLIC_STEPS),
            StepsInFraction)));
        IntProvider J = Score(DecimalTables.INDEX);
        (IntProvider[] Remainder, IntProvider HalfSquare) = DecimalTrigonometry.BuildRemainder(
            Sub(R1, Mul(StepsInFraction, STEP)), R2, 0, true, steps);

        /* F' = 10^(-2n) F, by its 2n places, within F's int, up to 9; from n = 5 on it is below 10^-11 of E,
         * and left out. */
        IntProvider Shift = Mul(N, 2);
        ProviderPredicate IsShortShift = IsAtMost(Shift, MANTISSA_DIGIT_COUNT);
        IntProvider FHigh = Lookup(DecimalTables.HALF_INVERSE_EXPONENTIALS);
        IntProvider FLow = Lookup(DecimalTables.HALF_INVERSE_EXPONENTIAL_LOWS);
        IntProvider FarHigh = If(IsShortShift, Div(FHigh, Pow(10, Shift)), 0);
        IntProvider FarLow = If(IsShortShift, Add(Mul(Mod(FHigh, Pow(10, Shift)),
            Pow(10, Sub(MANTISSA_DIGIT_COUNT, Shift))), Div(FLow, Pow(10, Shift))), 0);
        /* A and B, each with its low digits brought from 0 up to 10^9, as the core takes them. */
        IntProvider EHigh = Lookup(DecimalTables.HALF_EXPONENTIALS);
        IntProvider ELow = Lookup(DecimalTables.HALF_EXPONENTIAL_LOWS);
        IntProvider LowerLow = Sub(ELow, FarLow);
        IntProvider UpperLow = Add(ELow, FarLow);
        steps.Add(Assign(Lower, Add(Sub(EHigh, FarHigh), FloorDiv(LowerLow, MANTISSA_LIMIT))));
        steps.Add(Assign(Upper, Add(EHigh, FarHigh, FloorDiv(UpperLow, MANTISSA_LIMIT))));

        IntProvider Scale = Add(OneIf(IsAtLeast(J, DecimalTables.HYPERBOLIC_TENTH_SCALE_STEP)),
            OneIf(IsAtLeast(J, DecimalTables.HYPERBOLIC_HUNDREDTH_SCALE_STEP)));
        return new(J, Remainder, HalfSquare, Score(Lower), FloorMod(LowerLow, MANTISSA_LIMIT), Score(Upper),
            FloorMod(UpperLow, MANTISSA_LIMIT), Scale, N);
    }

    /* n times one of ln 10's ints, as Product gives it: from ProductBySmall's two partial products for few ln
     * 10s, and from Product's nine for more. */
    private static LimbProduct ProductOfSteps(IntProvider tens, int lnPart)
    {
        ProviderPredicate IsFew = IsBelow(tens, FEW_STEPS);
        LimbProduct Few = ProductBySmall(lnPart, tens);
        LimbProduct Many = Product(tens, lnPart);
        return new(If(IsFew, Few.High, Many.High), If(IsFew, Few.Low, Many.Low),
            If(IsFew, Few.Guard, Many.Guard));
    }

    /* A sum's first nine digits and what is left of it in units of the last of them, as
     * DecimalTrigonometry.GetLeadingDigits gives them, and for a first int of ten digits as well. */
    private static (IntProvider Mantissa, FloatProvider Fraction) GetLeadingDigits(IntProvider[] sum,
        IntProvider digits)
    {
        ProviderPredicate IsTen = IsAtLeast(digits, TEN_DIGIT_SUM);
        (IntProvider Mantissa, FloatProvider Fraction) = DecimalTrigonometry.GetLeadingDigits(sum, digits);
        return (If(IsTen, Div(sum[0], 10), Mantissa), FloatIf(IsTen, FloatAdd(FloatMul(FromInt(Mod(sum[0], 10)),
            TENTH), FloatMul(FromInt(sum[1]), PER_TEN_UNITS)), Fraction));
    }
}
