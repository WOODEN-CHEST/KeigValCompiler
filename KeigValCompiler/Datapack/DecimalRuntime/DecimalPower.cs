using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Roots of any degree and powers, as programs which raise ten to z = log10|x| / n, or y log10|x|, through the
 * core of DecimalExponential, each within one unit in the last place, and exact where the exact result has nine
 * digits. */
internal static class DecimalPower
{
    // Static fields.
    /* A degree from 10^9 on is too large for the long division, and is split as n = 10 D + b: a tenth of the
     * logarithm is divided by D, and that quotient z' taken to z = z' / (1 + d), for d = b / (10 D), below
     * 9 * 10^-9, as z' - z' d (1 - d), the term after it being below 10^-24. */
    private const int LARGE_DEGREE = 1_000_000_000;
    private const int DEGREE_SPLIT = 10;
    private const float DEGREE_SPLIT_FLOAT = 10f;
    private const int TENTH_OF_UNIT = MANTISSA_LIMIT / DEGREE_SPLIT;

    /* The quotient's digits past its first nine after the point, in units of 10^-9, and the lowest int's in
     * them. */
    private const float UNITS_PER_INT = 1e9f;
    private const float INTS_PER_UNIT = 1e-9f;
    private const float ONE = 1f;
    private const float NONE = 0f;
    private const int EVEN = 2;

    /* Pow. The second reduction's step is c = round(1000 u) = floor((D + 5 * 10^6) / 10^7), and its multiplier
     * s = round(10^7 / (1000 + c)), which makes v = V / 10^14 for V = 10^10 (s - 10^4) + D s, below 5.8 * 10^10
     * in size, held as its nine digits from 10^9 up and its nine below, both of V's sign. */
    private const int FINE_STEP_DIVISOR = 10_000_000;
    private const int FINE_STEP_ROUNDING = FINE_STEP_DIVISOR / 2;
    private const int FINE_NUMERATOR = DecimalTables.FINE_STEP_SCALE * DecimalTables.FINE_MULTIPLIER_SCALE;
    private const int MULTIPLIER_TENS = 10;

    /* K = log10(1 + v) / v = log10(e) (1 - v/2 + v^2/3 - ... + v^6/7), the next term, left out, being below 3 *
     * 10^-24 of it. The coefficients log10(e) / k to 27 digits: the highest nine as an int, then the next nine
     * as an int or what is left as a float, as each term needs. The test project checks them against their
     * definitions. */
    internal const int HALF_LOG10_E_HIGH = 217_147_240;
    internal const int HALF_LOG10_E_MIDDLE = 951_625_913;
    internal const float HALF_LOG10_E_LOW = 825564500f;
    internal const int THIRD_LOG10_E_HIGH = 144_764_827;
    internal const float THIRD_LOG10_E_REST = 301083940f;
    internal const int QUARTER_LOG10_E_HIGH = 108_573_620;
    internal const float QUARTER_LOG10_E_REST = 475812960f;
    internal const float FIFTH_LOG10_E = 0.0868589f;
    internal const float SIXTH_LOG10_E = 0.07238241f;
    internal const float SEVENTH_LOG10_E = 0.06204207f;

    /* K is summed as three ints, in units of 10^-9, 10^-18 and 10^-24, the lowest only to six digits, from
     * log10(e) to 27 digits, held with the middle int a billion less and the highest one more, so that the
     * middle sum stays inside int whichever way the terms go. */
    private const int SERIES_HIGH_START = DecimalExponential.LOG10_E_HIGH + 1;
    private const int SERIES_MIDDLE_START = DecimalExponential.LOG10_E_MIDDLE - MANTISSA_LIMIT;
    private const int SERIES_LOW_START = (DecimalExponential.LOG10_E_LOW + (LIMB / 2)) / LIMB;
    private const float FLOAT_UNITS_PER_LIMB = 1E-03f;

    /* The rest, at most about 10^13, is kept as an int in units of 10^4, which loses at most 5 * 10^3 of K's
     * units of 10^-27: its middle sum's part in units of 10^9 and its lowest's in units of 10^3. */
    private const float REST_PER_UNIT = 1E-04f;
    private const int REST_UNITS_PER_MIDDLE = 100_000;
    private const int REST_UNIT_IN_LOWEST = 10;
    private const float FLOAT_LIMB = 1E+09f;
    private const float FLOAT_PER_LIMB = 1E-09f;
    private const float HALF = 0.5f;

    /* The power's shift, s = 8 - E_y, or 17 - E_y where the logarithm's whole part is 0 and its fraction is
     * held a billion times larger, is kept from -2 to 35: beyond those the result saturates, or is 1 whichever
     * way its last digits went. The shifted whole part is kept to at most 11, which saturates as well. */
    private const int LOWEST_SHIFT = -2;
    private const int HIGHEST_SHIFT = 35;
    private const int WHOLE_SHIFT = MANTISSA_EXPONENT;
    private const int FRACTION_SHIFT = MANTISSA_EXPONENT + MANTISSA_DIGIT_COUNT;
    private const int GROUP_COUNT = 4;
    private const int LARGEST_SHIFTED_WHOLE = 11;

    /* Where ProductBySmall splits its large operand. */
    private const int SMALL_PRODUCT_SPLIT = 100_000;


    // Internal static methods.
    /* The degree-th root of value: 25 commands. z = log10|x| / n is the logarithm's sum of DecimalLogarithm, at
     * most about 6 * 10^-12 off, divided exactly: its whole part, then nine digits by DecimalBlocks' long
     * division, then the rest in float. A root keeps the value's sign, and the special values are what
     * TwoIntDecimalMath gave before it was a program: NaN for NaN, for the degree 0 or int.MinValue, and for an
     * even root of a negative value; the value itself for the degree 1; and for a negative degree, which is the
     * reciprocal of the root, Infinity for zero and zero for an infinity. */
    internal static ProviderProgram RootNProgram(DecimalOperand value, IntProvider degree,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(degree, nameof(degree));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Divisor = new("n.n");
        Register BorrowedHigh = new("n.f");

        List<ProgramStep> Steps = new();
        LogarithmSum Sum = DecimalLogarithm.BuildSum(DecimalLogarithm.BASE_TEN,
            new DecimalOperand(Abs(value.Mantissa), value.Exponent), "t", Steps);

        /* |n|, int.MinValue, whose magnitude no int holds, being read as int.MaxValue, and the divisor, guarded
         * for the degree 0, which gives NaN. */
        IntProvider DegreeMagnitude = Abs(Max(degree, -int.MaxValue));
        ProviderPredicate IsLarge = IsAtLeast(DegreeMagnitude, LARGE_DEGREE);
        Steps.Add(Assign(Divisor, Max(If(IsLarge, Div(DegreeMagnitude, DEGREE_SPLIT), DegreeMagnitude), 1)));
        IntProvider D = Score(Divisor);

        /* The logarithm's three ints, or a tenth of them for a large degree, the last digit cut off. */
        IntProvider High = If(IsLarge, Div(Sum.High, DEGREE_SPLIT), Sum.High);
        IntProvider Middle = If(IsLarge, Add(Mul(Mod(Sum.High, DEGREE_SPLIT), TENTH_OF_UNIT),
            Div(Sum.Middle, DEGREE_SPLIT)), Sum.Middle);
        IntProvider Low = If(IsLarge, Add(Mul(Mod(Sum.Middle, DEGREE_SPLIT), TENTH_OF_UNIT),
            Div(Sum.Low, DEGREE_SPLIT)), Sum.Low);

        /* z' = (High + Middle 10^-9 + Low 10^-18) / D: the whole part, then the nine digits after the point,
         * floor((r 10^9 + Middle) / D) for the whole part's remainder r, the long division giving r 10^9 / D,
         * and then the rest in float, in units of 10^-9, from 0 to 1. */
        IntProvider Whole = Div(High, D);
        LongDivision Division = DivideNineDigits(Mod(High, D), D, "n");
        Steps.AddRange(Division.Steps);
        IntProvider Carried = Add(Division.Remainder, Middle);
        IntProvider FractionHigh = Add(Division.Quotient, Div(Carried, D));
        FloatProvider Rest = FloatDiv(FloatAdd(FromInt(Mod(Carried, D)), FloatMul(FromInt(Low), INTS_PER_UNIT)),
            FromInt(D));

        /* z' d (1 - d) in units of 10^-9, at most 9, which may borrow from the digits above; z' is taken from
         * the whole part and the nine digits, the rest moving it by less than 10^-17. Only a large degree
         * works it out. */
        FloatProvider Share = FloatDiv(FromInt(Mod(DegreeMagnitude, DEGREE_SPLIT)),
            FloatMul(FromInt(D), DEGREE_SPLIT_FLOAT));
        FloatProvider Correction = FloatIf(IsLarge, FloatMul(FloatAdd(FromInt(Whole),
            FloatMul(FromInt(FractionHigh), INTS_PER_UNIT)), Share, FloatSub(ONE, Share), UNITS_PER_INT), NONE);
        FloatProvider Past = FloatSub(Rest, Correction);
        /* A rest which rounds up to 1 in float is kept below it. */
        IntProvider Borrow = Min(FromFloat(FloatFloor(Past)), 0);
        Steps.Add(Assign(BorrowedHigh, Add(FractionHigh, Borrow)));
        IntProvider Borrowed = Score(BorrowedHigh);
        ProviderPredicate IsBorrowing = IsBelow(Borrowed, 0);
        IntProvider FractionLow = Min(FromFloat(FloatFloor(FloatMul(FloatSub(Past, FromInt(Borrow)),
            UNITS_PER_INT))), MAX_MANTISSA);

        /* z is negative where exactly one of log10|x| and n is. */
        ProviderPredicate IsBelowOne = IsBelow(value.Exponent, 0);
        ProviderPredicate IsDegreeNegative = IsBelow(degree, 0);
        ProviderPredicate IsPowerNegative = AnyOf(AllOf(IsBelowOne, Not(IsDegreeNegative)),
            AllOf(Not(IsBelowOne), IsDegreeNegative));
        return DecimalExponential.BuildPowerOfTen("root", Steps, IsPowerNegative,
            Sub(Whole, OneIf(IsBorrowing)), If(IsBorrowing, Add(Borrowed, MANTISSA_LIMIT), Borrowed),
            FractionLow, new[]
            {
                ReturnNaN(AnyOf(IsNaN(value), IsEqual(degree, 0), IsEqual(degree, int.MinValue),
                    AllOf(IsNegative(value), IsEqual(Mod(degree, EVEN), 0)))),
                ReturnValue(IsEqual(degree, 1), value),
                ReturnInfinity(AllOf(IsZero(value), IsDegreeNegative), 1),
                ReturnZero(AnyOf(IsZero(value), AllOf(IsInfinity(value), IsDegreeNegative))),
                ReturnValue(IsInfinity(value), value)
            }, If(IsNegative(value), -1, 1), result);
    }

    /* value^power: 38 commands, within one unit in the last place, and exact where the exact result has nine
     * digits, as 2^10, 4^0.5 and 10^-3 have. z = y log10|x|, which may reach 10^9, was at most 3.6 * 10^-12 off
     * on 300,000 sampled pairs, where the exponential's core allows 1.35 * 10^-10: log10|x| to about twenty
     * digits, by two reductions, the logarithm's of DecimalLogarithm and a second to within 5.8 * 10^-4 of 1,
     * through tables of 27 digits, and the series of the logarithm of what is left, from which v and K =
     * log10(1 + v) / v are exact enough that the logarithm keeps its digits however near x is to 1, and then
     * multiplied by y's mantissa once, exactly. A whole power of a negative value has the sign of that power's
     * parity, as TwoIntDecimal.IsOddInteger decides it, and the special values are those TwoIntDecimalMath gave
     * before Pow was a program: 1 for a power of 0 and for the value 1, even with NaN; NaN for NaN and for a
     * negative value to a power which is not whole; to an infinite power, 1 for -1, Infinity where the
     * magnitude grows and 0 where it shrinks; for an infinite value, an infinity to a positive power and 0 to a
     * negative one; and for zero, 0 to a positive power and Infinity to a negative one. */
    internal static ProviderProgram PowProgram(DecimalOperand value, DecimalOperand power,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(power, nameof(power));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        List<ProgramStep> Steps = new();
        (IntProvider VH, IntProvider VL, ProviderPredicate IsVNegative) = BuildReductions(value, Steps);
        (IntProvider K1, IntProvider K2, IntProvider K3) = BuildSeries(VH, VL, IsVNegative, Steps);
        (IntProvider VK2, IntProvider VK1, IntProvider VK0) = BuildScaledSeries(VH, VL, K1, K2, K3, Steps);

        /* The logarithm's magnitude, W + F: W the whole number of tens, e or |e| - 1, and the fraction F =
         * log10(100 / R) + log10(10^4 / s) + log10(1 + v), or 1 less each of those below 1, in five ints from
         * units of 1 to 10^-36, the last for a logarithm near 0, where log10(1 + v) = v K is all of it. */
        IntProvider Exponent = Min(Max(value.Exponent, MIN_EXPONENT), MAX_EXPONENT);
        ProviderPredicate IsBelowOne = IsBelow(value.Exponent, 0);
        IntProvider Whole = If(IsBelowOne, Sub(-1, Exponent), Exponent);
        ProviderPredicate IsWholeZero = IsEqual(Whole, 0);
        IntProvider[] Fraction = BuildFraction(IsBelowOne, IsVNegative, VK2, VK1, VK0, Steps);

        /* Held as four ints from units of 1, or, where W is 0, a billion times larger, which keeps a logarithm
         * near 0 to twenty digits; and moved to the power's exponent. */
        IntProvider[] Logarithm = new IntProvider[]
        {
            If(IsWholeZero, Add(Mul(Fraction[0], MANTISSA_LIMIT), Fraction[1]), Add(Whole, Fraction[0])),
            If(IsWholeZero, Fraction[2], Fraction[1]),
            If(IsWholeZero, Fraction[3], Fraction[2]),
            If(IsWholeZero, Fraction[4], Fraction[3])
        };
        IntProvider Shift = Min(Max(Sub(If(IsWholeZero, FRACTION_SHIFT, WHOLE_SHIFT), power.Exponent),
            LOWEST_SHIFT), HIGHEST_SHIFT);
        IntProvider[] Shifted = BuildShift(Logarithm, Shift, Steps);

        (IntProvider ZWhole, IntProvider ZHigh, IntProvider ZLow) = BuildProduct(power, Shifted, Steps);

        /* z is negative where exactly one of y and log10|x| is. */
        ProviderPredicate IsPowerPositive = IsAbove(power.Mantissa, 0);
        ProviderPredicate IsZNegative = AnyOf(AllOf(IsPowerPositive, IsBelowOne),
            AllOf(Not(IsPowerPositive), Not(IsBelowOne)));
        (ProviderPredicate IsWhole, ProviderPredicate IsOdd) = ClassifyPower(power);
        IntProvider ResultSign = If(AllOf(IsNegative(value), IsOdd), -1, 1);
        ProviderPredicate IsAboveOne = AnyOf(IsAbove(value.Exponent, 0), AllOf(IsEqual(value.Exponent, 0),
            IsAbove(Abs(value.Mantissa), MIN_MANTISSA)));
        ProviderPredicate IsUnitMagnitude = AllOf(IsEqual(Abs(value.Mantissa), MIN_MANTISSA),
            IsEqual(value.Exponent, 0));
        ProviderPredicate IsGrowing = AnyOf(AllOf(IsAboveOne, IsPowerPositive),
            AllOf(Not(IsAboveOne), Not(IsPowerPositive)));
        return DecimalExponential.BuildPowerOfTen("power", Steps, IsZNegative, ZWhole, ZHigh, ZLow, new[]
        {
            ReturnOne(AnyOf(IsZero(power), AllOf(IsEqual(value.Mantissa, MIN_MANTISSA),
                IsEqual(value.Exponent, 0)), AllOf(IsInfinity(power), IsUnitMagnitude))),
            ReturnNaN(AnyOf(IsNaN(value), IsNaN(power))),
            ReturnInfinity(AllOf(IsInfinity(power), IsGrowing), 1),
            ReturnInfinity(AllOf(IsInfinity(value), IsPowerPositive), ResultSign),
            ReturnInfinity(AllOf(IsZero(value), Not(IsPowerPositive)), 1),
            ReturnZero(AnyOf(IsInfinity(power), IsInfinity(value), IsZero(value))),
            ReturnNaN(AllOf(IsNegative(value), Not(IsWhole)))
        }, ResultSign, result);
    }


    // Private static methods.
    /* The reductions of |x|'s mantissa m: the steps which assign the first's index and D, and the second's
     * index and V's two parts; and V's magnitude as VH, at most 57, and VL, below 10^9, and whether v is
     * negative. */
    private static (IntProvider High, IntProvider Low, ProviderPredicate IsNegative) BuildReductions(
        DecimalOperand value, List<ProgramStep> steps)
    {
        Register Difference = new("p.d");
        Register Tens = new("p.vt");
        Register SignedHigh = new("p.vh");
        Register SignedLow = new("p.vl");
        IntProvider Mantissa = Min(Max(Abs(value.Mantissa), MIN_MANTISSA), MAX_MANTISSA);
        IntProvider D = DecimalLogarithm.BuildReduction(Mantissa, Difference, steps);

        steps.Add(Assign(DecimalTables.FINE_INDEX, Sub(FloorDiv(Add(D, FINE_STEP_ROUNDING), FINE_STEP_DIVISOR),
            DecimalTables.FIRST_FINE_STEP)));
        IntProvider FineDivisor = Add(Score(DecimalTables.FINE_INDEX),
            DecimalTables.FINE_STEP_SCALE + DecimalTables.FIRST_FINE_STEP);
        IntProvider Multiplier = Div(Add(FINE_NUMERATOR, Div(FineDivisor, 2)), FineDivisor);
        /* V = T 10^9 + L, T = 10 (s - 10^4) + sign(D) (|D| s div 10^9) and L = sign(D) (|D| s mod 10^9), which
         * may differ in sign; a unit is moved between them so that both have V's. */
        LimbProduct Scaled = ProductBySmall(Abs(D), Multiplier);
        /* T is kept, since the two commands after this one read it five times. */
        steps.Add(Assign(Tens, Add(Mul(Sub(Multiplier, DecimalTables.FINE_MULTIPLIER_SCALE), MULTIPLIER_TENS),
            Mul(Sign(D), Scaled.High))));
        IntProvider High = Score(Tens);
        IntProvider Low = Mul(Sign(D), Scaled.Low);
        steps.Add(Assign(SignedHigh, If(AllOf(IsAbove(High, 0), IsBelow(Low, 0)), Sub(High, 1),
            If(AllOf(IsBelow(High, 0), IsAbove(Low, 0)), Add(High, 1), High))));
        steps.Add(Assign(SignedLow, Add(Low, Mul(Sub(High, Score(SignedHigh)), MANTISSA_LIMIT))));
        return (Abs(Score(SignedHigh)), Abs(Score(SignedLow)),
            AnyOf(IsBelow(Score(SignedHigh), 0), IsBelow(Score(SignedLow), 0)));
    }

    /* K = log10(e) - sigma C2 + C3 - sigma C4 + C5 - sigma C6 + C7 for v = sigma |V| / 10^14, in units of
     * 10^-27, Ck being log10(e) / k |v|^(k - 1) 10^27: the steps which work it out, and K as k1 10^-9 + k2
     * 10^-18 + k3 10^-24. C2, C3 and C4 are worked out from limbs, C2 = log10(e) / 2 |V| 10^13 exactly but for
     * what is below 10^6, C3 = log10(e) / 3 |V|^2 10^-1 from |V|^2 to sixteen digits and C4 = log10(e) / 4
     * |V|^3 10^-15 from |V|^3 to ten, and what they leave below their ints, with C5 to C7, which reach 10^13,
     * as a float. Each int of a term is split at the sums' units, the pieces of the middle sum being at most
     * about 2.1 * 10^9 all told. */
    private static (IntProvider High, IntProvider Middle, IntProvider Low) BuildSeries(IntProvider vh,
        IntProvider vl, ProviderPredicate isNegative, List<ProgramStep> steps)
    {
        Register SquareMiddle = new("p.q");
        Register CubeLow = new("p.t");
        Register CubeHigh = new("p.u");
        Register FloatMiddle = new("p.f");
        Register LowSum = new("p.kl");
        Register MiddleSum = new("p.km");
        Register HighSum = new("p.kh");
        IntProvider Opposite = If(isNegative, 1, -1);

        /* |V|^2 = Q2H 10^18 + Q2M 10^9 + Q2L, 2 VH VL being split at VL's last three digits. */
        LimbProduct LowSquare = Product(vl, vl);
        IntProvider TwiceHigh = Mul(vh, 2);
        IntProvider SquareCross = Mul(TwiceHigh, Div(vl, LIMB));
        steps.Add(Assign(SquareMiddle, Add(Mul(Mod(SquareCross, TWO_LIMBS), LIMB),
            Mul(TwiceHigh, Mod(vl, LIMB)), LowSquare.High)));
        IntProvider Q2M = Mod(Score(SquareMiddle), MANTISSA_LIMIT);
        IntProvider Q2H = Add(Mul(vh, vh), Div(SquareCross, TWO_LIMBS),
            Div(Score(SquareMiddle), MANTISSA_LIMIT));
        IntProvider Q2L = LowSquare.Low;

        /* |V|^3 to ten digits, T3H 10^27 + T3L 10^21, from VH Q2H 10^27, (VH Q2M + VL Q2H) 10^18 and the high
         * part of VL Q2M 10^9. */
        LimbProduct ByHigh = ProductBySmall(vl, Q2H);
        IntProvider CubeCross = Mul(vh, Div(Q2M, LIMB));
        steps.Add(Assign(CubeLow, Add(Mod(CubeCross, TWO_LIMBS), Div(Mul(vh, Mod(Q2M, LIMB)), LIMB),
            Div(ByHigh.Low, LIMB), Div(Product(vl, Q2M).High, LIMB))));
        IntProvider T3L = Mod(Score(CubeLow), TWO_LIMBS);
        /* Kept, since the product with g1 reads each of its limbs several times. */
        steps.Add(Assign(CubeHigh, Add(Mul(vh, Q2H), Div(CubeCross, TWO_LIMBS), ByHigh.High,
            Div(Score(CubeLow), TWO_LIMBS))));
        IntProvider T3H = Score(CubeHigh);

        /* C2's pieces: e1 VH 10^13 as its top six digits at 10^16 and its last three at 10^13; e1 VL 10^4 as a
         * product, at 10^13 and 10^4; e2 VH 10^4 as its top six digits at 10^7 and its last three at 10^4; and
         * e2 VL 10^-5 by its product's high part, at 10^4. The last two digits of the top six of e1 VH and the
         * low five of the product's high part, both at 10^13, are added first, so that the middle sum takes one
         * piece of them. */
        IntProvider HalfTop = Mul(vh, HALF_LOG10_E_HIGH / LIMB);
        IntProvider HalfBottom = Mul(vh, HALF_LOG10_E_HIGH % LIMB);
        LimbProduct HalfLow = Product(vl, HALF_LOG10_E_HIGH);
        IntProvider HalfNextTop = Mul(vh, HALF_LOG10_E_MIDDLE / LIMB);
        IntProvider HalfNextBottom = Mul(vh, HALF_LOG10_E_MIDDLE % LIMB);
        IntProvider HalfNextLow = Product(vl, HALF_LOG10_E_MIDDLE).High;
        IntProvider HalfCarried = Add(Mul(Mod(HalfTop, PowerOfTen(2)), LIMB), Mod(HalfLow.High, PowerOfTen(5)));
        IntProvider HalfHigh = Add(Div(HalfTop, PowerOfTen(2)), Div(HalfLow.High, PowerOfTen(5)),
            Div(HalfCarried, PowerOfTen(5)));
        IntProvider HalfMiddle = Add(Mul(Mod(HalfCarried, PowerOfTen(5)), PowerOfTen(4)),
            Mul(HalfBottom, PowerOfTen(4)), Div(HalfLow.Low, PowerOfTen(5)), Div(HalfNextTop, PowerOfTen(2)),
            Div(HalfNextLow, PowerOfTen(5)));
        IntProvider HalfLowest = Add(Mul(Mod(HalfLow.Low, PowerOfTen(5)), 10),
            Mul(Mod(HalfNextTop, PowerOfTen(2)), PowerOfTen(4)), Mul(HalfNextBottom, 10),
            Mul(Mod(HalfNextLow, PowerOfTen(5)), 10));

        /* C3's: f1 Q2H 10^8 as its top six digits at 10^11 and its last three at 10^8, and f1 Q2M 10^-1 as a
         * product, at 10^8 and 10^-1. */
        IntProvider ThirdTop = Mul(Q2H, THIRD_LOG10_E_HIGH / LIMB);
        IntProvider ThirdBottom = Mul(Q2H, THIRD_LOG10_E_HIGH % LIMB);
        LimbProduct ThirdLow = Product(Q2M, THIRD_LOG10_E_HIGH);
        IntProvider ThirdHigh = Div(ThirdTop, PowerOfTen(7));
        IntProvider ThirdMiddle = Add(Mul(Mod(ThirdTop, PowerOfTen(7)), PowerOfTen(2)), Div(ThirdBottom, 10),
            Div(ThirdLow.High, 10));
        IntProvider ThirdLowest = Add(Mul(Mod(ThirdBottom, 10), PowerOfTen(5)),
            Mul(Mod(ThirdLow.High, 10), PowerOfTen(5)), Div(ThirdLow.Low, PowerOfTen(4)));

        /* C4's: g1 T3H 10^3 as a product, at 10^12 and 10^3. */
        LimbProduct QuarterLow = Product(T3H, QUARTER_LOG10_E_HIGH);
        IntProvider QuarterMiddle = Add(Mul(QuarterLow.High, LIMB), Div(QuarterLow.Low, TWO_LIMBS));
        IntProvider QuarterLowest = Mod(QuarterLow.Low, TWO_LIMBS);

        /* The rest, in units of 10^-27: e3 VH 10^-5; f1 Q2L 10^-10, f2 Q2H 10^-1 and f2 Q2M 10^-10; g2 T3H
         * 10^-6 and g1 T3L 10^-3; and C5 - sigma C6 + C7, from Q2 = Q2H 10^9 + Q2M, which is |V|^2 / 10^9, as
         * Q2^2 (c5 10^-11 - sigma c6 |V| 10^-25 + c7 Q2 10^-30), its part from 10^9 up the middle sum's. */
        FloatProvider Q2 = FloatAdd(FloatMul(FromInt(Q2H), FLOAT_LIMB), FromInt(Q2M));
        FloatProvider V = FloatAdd(FloatMul(FromInt(vh), FLOAT_LIMB), FromInt(vl));
        FloatProvider Rest = FloatAdd(
            FloatMul(FromInt(Opposite), FloatAdd(FloatMul(FromInt(vh), HALF_LOG10_E_LOW, 1E-05f),
                FloatMul(FromInt(T3H), QUARTER_LOG10_E_REST, 1E-06f),
                FloatMul(FromInt(T3L), QUARTER_LOG10_E_HIGH, FLOAT_UNITS_PER_LIMB))),
            FloatMul(FromInt(Q2L), THIRD_LOG10_E_HIGH, 1E-10f),
            FloatMul(THIRD_LOG10_E_REST, FloatAdd(FloatMul(FromInt(Q2H), 0.1f),
                FloatMul(FromInt(Q2M), 1E-10f))),
            FloatMul(Q2, Q2, FloatAdd(FloatMul(FIFTH_LOG10_E, 1E-11f),
                FloatMul(FromInt(Opposite), SIXTH_LOG10_E, V, 1E-25f), FloatMul(SEVENTH_LOG10_E, Q2, 1E-30f))));
        steps.Add(Assign(FloatMiddle, FromFloat(FloatFloor(FloatAdd(FloatMul(Rest, REST_PER_UNIT), HALF)))));
        IntProvider RestMiddle = FloorDiv(Score(FloatMiddle), REST_UNITS_PER_MIDDLE);
        IntProvider RestLowest = Mul(FloorMod(Score(FloatMiddle), REST_UNITS_PER_MIDDLE), REST_UNIT_IN_LOWEST);

        steps.Add(Assign(LowSum, Add(SERIES_LOW_START, Mul(Opposite, Add(HalfLowest, QuarterLowest)),
            ThirdLowest, RestLowest)));
        steps.Add(Assign(MiddleSum, Add(SERIES_MIDDLE_START, Mul(Opposite, Add(HalfMiddle, QuarterMiddle)),
            ThirdMiddle, RestMiddle, FloorDiv(Score(LowSum), TWO_LIMBS))));
        steps.Add(Assign(HighSum, Add(SERIES_HIGH_START, Mul(Opposite, HalfHigh), ThirdHigh,
            FloorDiv(Score(MiddleSum), MANTISSA_LIMIT))));
        return (Score(HighSum), FloorMod(Score(MiddleSum), MANTISSA_LIMIT), FloorMod(Score(LowSum), TWO_LIMBS));
    }

    /* |V| K 10^16 as three ints of nine digits, highest first, the steps which work it out: VL by k1 and k2 as
     * products, VH by each of k1 and k2 as their top six digits and their last three, VH k3 10, and VL k3 10^-8
     * as a float. The pieces' last two digits which fall at 10^7 and at 10^16 are added first. */
    private static (IntProvider High, IntProvider Middle, IntProvider Low) BuildScaledSeries(IntProvider vh,
        IntProvider vl, IntProvider k1, IntProvider k2, IntProvider k3, List<ProgramStep> steps)
    {
        Register FirstHigh = new("p.h1");
        Register SecondHigh = new("p.h2");
        Register LowSum = new("p.v0");
        Register MiddleSum = new("p.v1");
        Register HighSum = new("p.v2");
        /* The products' high parts are kept, since the sums read each of them three times. */
        steps.Add(Assign(FirstHigh, Product(vl, k1).High));
        steps.Add(Assign(SecondHigh, Product(vl, k2).High));
        LimbProduct ByFirst = new(Score(FirstHigh), Product(vl, k1).Low, Product(vl, k1).Guard);
        LimbProduct BySecond = new(Score(SecondHigh), Product(vl, k2).Low, Product(vl, k2).Guard);
        IntProvider FirstTop = Mul(vh, Div(k1, LIMB));
        IntProvider FirstBottom = Mul(vh, Mod(k1, LIMB));
        IntProvider SecondTop = Mul(vh, Div(k2, LIMB));
        IntProvider SecondBottom = Mul(vh, Mod(k2, LIMB));
        IntProvider LowCarried = Add(Mod(ByFirst.Low, PowerOfTen(2)), Mod(BySecond.High, PowerOfTen(2)),
            Mod(SecondBottom, PowerOfTen(2)));
        IntProvider MiddleCarried = Add(Mod(ByFirst.High, PowerOfTen(2)), Mod(FirstBottom, PowerOfTen(2)));
        steps.Add(Assign(LowSum, Add(Mul(Mod(LowCarried, PowerOfTen(2)), PowerOfTen(7)),
            Div(BySecond.Low, PowerOfTen(2)), Mul(vh, k3, 10),
            FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(vl), FromInt(k3), 1E-08f), HALF))))));
        steps.Add(Assign(MiddleSum, Add(Mul(Mod(MiddleCarried, PowerOfTen(2)), PowerOfTen(7)),
            Div(ByFirst.Low, PowerOfTen(2)), Div(BySecond.High, PowerOfTen(2)), Mul(SecondTop, 10),
            Div(SecondBottom, PowerOfTen(2)), Div(LowCarried, PowerOfTen(2)),
            Div(Score(LowSum), MANTISSA_LIMIT))));
        steps.Add(Assign(HighSum, Add(Div(ByFirst.High, PowerOfTen(2)), Mul(FirstTop, 10),
            Div(FirstBottom, PowerOfTen(2)), Div(MiddleCarried, PowerOfTen(2)),
            Div(Score(MiddleSum), MANTISSA_LIMIT))));
        return (Score(HighSum), Mod(Score(MiddleSum), MANTISSA_LIMIT), Mod(Score(LowSum), MANTISSA_LIMIT));
    }

    /* The logarithm's fraction F in five ints, from units of 1, which is 0 or 1, to 10^-36: the tables'
     * entries, turned over below 1, where F is 1 less each of them, and v K = |V| K 10^-14 with v's sign,
     * turned over likewise, which is |V| K 10^16 at 10^-30; and the steps which sum the ints from 10^-27 up. */
    private static IntProvider[] BuildFraction(ProviderPredicate isBelowOne, ProviderPredicate isVNegative,
        IntProvider vk2, IntProvider vk1, IntProvider vk0, List<ProgramStep> steps)
    {
        Register ThirdSum = new("p.s3");
        Register SecondSum = new("p.s2");
        Register FirstSum = new("p.s1");
        IntProvider TableSign = If(isBelowOne, -1, 1);
        IntProvider SeriesSign = If(AnyOf(AllOf(isBelowOne, Not(isVNegative)), AllOf(Not(isBelowOne),
            isVNegative)), -1, 1);
        IntProvider FourthSum = Mul(SeriesSign, Mul(Mod(vk0, LIMB), TWO_LIMBS));
        FloatProvider TableRest = FloatAdd(FloatLookup(DecimalTables.LOG10_STEP_LOW_RESIDUALS),
            FloatLookup(DecimalTables.LOG10_FINE_STEP_RESIDUALS), HALF);
        steps.Add(Assign(ThirdSum, Add(Mul(TableSign, FromFloat(FloatFloor(TableRest))),
            Mul(SeriesSign, Add(Mul(Mod(vk1, LIMB), TWO_LIMBS), Div(vk0, LIMB))),
            FloorDiv(FourthSum, MANTISSA_LIMIT))));
        steps.Add(Assign(SecondSum, Add(Mul(TableSign, Add(Lookup(DecimalTables.LOG10_STEP_MIDDLES),
            Lookup(DecimalTables.LOG10_FINE_STEP_MIDDLES))), Mul(SeriesSign, Add(Mul(Mod(vk2, LIMB), TWO_LIMBS),
            Div(vk1, LIMB))), FloorDiv(Score(ThirdSum), MANTISSA_LIMIT))));
        steps.Add(Assign(FirstSum, Add(Mul(TableSign, Add(Lookup(DecimalTables.LOG10_STEPS),
            Lookup(DecimalTables.LOG10_FINE_STEPS))), Mul(SeriesSign, Div(vk2, LIMB)),
            FloorDiv(Score(SecondSum), MANTISSA_LIMIT))));
        return new IntProvider[]
        {
            Add(OneIf(isBelowOne), FloorDiv(Score(FirstSum), MANTISSA_LIMIT)),
            FloorMod(Score(FirstSum), MANTISSA_LIMIT), FloorMod(Score(SecondSum), MANTISSA_LIMIT),
            FloorMod(Score(ThirdSum), MANTISSA_LIMIT), FloorMod(FourthSum, MANTISSA_LIMIT)
        };
    }

    /* The logarithm of four ints, its whole part below 2 * 10^9 and three of nine digits after the point, moved
     * right by s places, s from -2 to 35: the steps which keep its whole part, at most 11, and its two ints
     * after the point, and those three, then a fourth after them, which is read once. With s = 9q + r, each int
     * of the result is (G[j - q - 1] mod 10^r) 10^(9 - r) + G[j - q] div 10^r over the groups of nine digits,
     * the whole part's held as two. */
    private static IntProvider[] BuildShift(IntProvider[] logarithm, IntProvider shift, List<ProgramStep> steps)
    {
        Register Places = new("p.sh");
        Register Whole = new("p.l0");
        Register First = new("p.l1");
        Register Second = new("p.l2");
        /* The shift is kept, since each of the four ints reads it several times. */
        steps.Add(Assign(Places, shift));
        IntProvider Quotient = FloorDiv(Score(Places), MANTISSA_DIGIT_COUNT);
        IntProvider Below = Pow(10, FloorMod(Score(Places), MANTISSA_DIGIT_COUNT));
        IntProvider Above = Pow(10, Sub(MANTISSA_DIGIT_COUNT, FloorMod(Score(Places), MANTISSA_DIGIT_COUNT)));
        /* The groups from the whole part's billions down, which index - 1 gives. */
        IntProvider[] Groups = new IntProvider[]
        {
            Div(logarithm[0], MANTISSA_LIMIT), Mod(logarithm[0], MANTISSA_LIMIT), logarithm[1], logarithm[2],
            logarithm[3]
        };
        IntProvider GetGroup(int index) => ((index >= -1) && (index < GROUP_COUNT)) ? Groups[index + 1] : 0;
        IntProvider GetPart(int place) => ByCases(-1, GROUP_COUNT - 1, Case => IsAtLeast(Quotient, Case),
            Case => Add(Mul(Mod(GetGroup(place - Case - 1), Below), Above),
                Div(GetGroup(place - Case), Below)));

        /* The whole part, of up to ten digits, is its own case: moved left it is kept below 12 first. */
        IntProvider GetWhole(int quotient) => quotient switch
        {
            -1 => Add(Mul(Min(logarithm[0], LARGEST_SHIFTED_WHOLE), Above), Div(logarithm[1], Below)),
            0 => Div(logarithm[0], Below),
            1 => Div(Groups[0], Below),
            _ => 0
        };
        steps.Add(Assign(Whole, Min(ByCases(-1, GROUP_COUNT - 1, Case => IsAtLeast(Quotient, Case), GetWhole),
            LARGEST_SHIFTED_WHOLE)));
        steps.Add(Assign(First, GetPart(1)));
        steps.Add(Assign(Second, GetPart(2)));
        return new IntProvider[] { Score(Whole), Score(First), Score(Second), GetPart(3) };
    }

    /* z = |y| times the shifted logarithm, as its mantissa M_y times it: the steps which sum its two ints after
     * the point and its whole part's nine digits, and its whole part, 10^9 where it is that much or more, which
     * saturates, and those two ints. */
    private static (IntProvider Whole, IntProvider High, IntProvider Low) BuildProduct(DecimalOperand power,
        IntProvider[] shifted, List<ProgramStep> steps)
    {
        Register LowSum = new("p.zl");
        Register HighSum = new("p.zh");
        Register WholeSum = new("p.zw");
        IntProvider Mantissa = Min(Max(Abs(power.Mantissa), MIN_MANTISSA), MAX_MANTISSA);
        IntProvider WholeTop = Mul(Div(Mantissa, LIMB), shifted[0]);
        LimbProduct ByFirst = Product(Mantissa, shifted[1]);
        LimbProduct BySecond = Product(Mantissa, shifted[2]);
        steps.Add(Assign(LowSum, Add(BySecond.Low, FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(Mantissa),
            FromInt(shifted[3]), FLOAT_PER_LIMB), HALF))))));
        steps.Add(Assign(HighSum, Add(ByFirst.Low, BySecond.High, Div(Score(LowSum), MANTISSA_LIMIT))));
        steps.Add(Assign(WholeSum, Add(Mul(Mod(WholeTop, TWO_LIMBS), LIMB),
            Mul(Mod(Mantissa, LIMB), shifted[0]), ByFirst.High, Div(Score(HighSum), MANTISSA_LIMIT))));
        ProviderPredicate IsSaturating = IsAtLeast(Add(Div(WholeTop, TWO_LIMBS),
            Div(Score(WholeSum), MANTISSA_LIMIT)), 1);
        return (If(IsSaturating, MANTISSA_LIMIT, Mod(Score(WholeSum), MANTISSA_LIMIT)),
            Mod(Score(HighSum), MANTISSA_LIMIT), Mod(Score(LowSum), MANTISSA_LIMIT));
    }

    /* The exact product of a magnitude below 10^9 and one below 10^5 / 10, the first split at 10^5: as
     * Product's, its high nine digits and its low nine, from two products, each of which reads the small
     * magnitude once, where Product reads each of its limbs several times. Both partial products and the low
     * sum, below 2.1 * 10^9, stay inside int. */
    private static LimbProduct ProductBySmall(IntProvider large, IntProvider small)
    {
        IntProvider Upper = Mul(Div(large, SMALL_PRODUCT_SPLIT), small);
        IntProvider LowSum = Add(Mul(Mod(Upper, MANTISSA_LIMIT / SMALL_PRODUCT_SPLIT), SMALL_PRODUCT_SPLIT),
            Mul(Mod(large, SMALL_PRODUCT_SPLIT), small));
        return new(Add(Div(Upper, MANTISSA_LIMIT / SMALL_PRODUCT_SPLIT), Div(LowSum, MANTISSA_LIMIT)),
            Mod(LowSum, MANTISSA_LIMIT), Mod(Div(LowSum, TWO_LIMBS), LIMB));
    }

    /* Whether a power, finite and other than 0, is a whole number, and whether it is an odd one: a whole number
     * of tens from an exponent of nine on, or one whose digits after the point are 0, with its units digit as
     * the mantissa's last integer digit. */
    private static (ProviderPredicate IsWhole, ProviderPredicate IsOdd) ClassifyPower(DecimalOperand power)
    {
        IntProvider Magnitude = Abs(power.Mantissa);
        IntProvider FractionScale = Pow(10, Min(Max(Sub(MANTISSA_EXPONENT, power.Exponent), 0),
            MANTISSA_EXPONENT));
        ProviderPredicate IsWhole = AllOf(Not(IsNaN(power)), Not(IsInfinity(power)),
            AnyOf(IsAtLeast(power.Exponent, MANTISSA_EXPONENT), AllOf(IsAtLeast(power.Exponent, 0),
                IsEqual(Mod(Magnitude, FractionScale), 0))));
        ProviderPredicate IsOdd = AllOf(IsWhole, IsAtMost(power.Exponent, MANTISSA_EXPONENT),
            IsEqual(Mod(Div(Magnitude, FractionScale), EVEN), 1));
        return (IsWhole, IsOdd);
    }
}
