using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Atan, Atan2, Asin and Acos as programs, each within one unit in the last place. Each is the angle of two
 * magnitudes, a numerator a and a denominator b, of a number n of quarter turns and a sign s: with t the smaller
 * over the larger, the angle's magnitude is
 *     n pi/2 + s atan(t),
 * n being 1 where a is the larger, else 2 for a negative b and 0 for a positive one, and s -1 where exactly one
 * of a being the larger and b being negative holds. atan(t), t from 0 to 1, is atan(t_j) + atan(u), t_j = j/10
 * being the nearest tenth to t and
 *     u = (P - t_j Q) / (Q + t_j P),
 * P and Q the smaller and the larger magnitude: the numerator and the denominator are worked out exactly in ints
 * and divided by DecimalBlocks' long division, u being at most 0.05 in size, and
 *     atan(u) = u - u^3/3 + u^5/5 - u^7/7 + u^9/9,
 * the next term below 10^-13 of u, the terms after u in float. Where n and j are both 0, the angle is
 * t (1 + r), r = -t^2/3 + t^4/5 - ..., worked out on the quotient's own digits, so that a result near 0 keeps
 * every digit; elsewhere atan(t_j), which the tables hold to 10^-18, u and the float are summed in two ints after
 * the point, the whole part apart, and rounded. */
internal static class DecimalInverseTrigonometry
{
    // Static fields.
    /* pi/4, pi/2, 3pi/4 and pi to nine digits, the special results. */
    private const int QUARTER_PI = 785_398_163;
    private const int HALF_PI = 157_079_633;
    private const int THREE_QUARTER_PI = 235_619_449;
    private const int PI = 314_159_265;

    /* pi = 3.141592653 589793238 4626..., as its whole part and two ints of nine digits after the point, and
     * pi/2 as DecimalTrigonometry holds it. The test project checks them. */
    internal const int PI_WHOLE = 3;
    internal const int PI_FIRST = 141_592_653;
    internal const int PI_SECOND = 589_793_238;

    /* Values below 10^-5 are their own arc tangents and arc sines to the nearest decimal of nine digits, and
     * below 10^-9 their arc cosine is pi/2. 1 - x^2 is worked out for exponents from -9 to -1, below 1. */
    private const int LOWEST_EXPONENT = -5;
    private const int LOWEST_COSINE_EXPONENT = -9;
    private const int HIGHEST_COSINE_EXPONENT = -1;

    /* 1 - x^2 is held in units of 10^-18, W = 10^18 - a^2 10^(2e + 2), and moved left by an even number of
     * places to an X of 17 or 18 digits, whose root has nine. */
    private const int ROOT_DIGITS = 2 * MANTISSA_DIGIT_COUNT;

    /* j is 0 from three decades apart on, where t is below 1/100; and the quotient's shift into the sum's
     * units is held between these, past which the parts it moves are 0 or unused. */
    private const int NEAREST_DECADES = 2;
    private const int HIGHEST_SHIFT = 5;
    private const int LOWEST_SHIFT = -40;
    private const int SHIFT_OFFSET = 15;
    private const int HIGH_SHIFT_LIMIT = -3;
    private const int DIGIT_SHIFT = 6;
    private const int LOW_SHIFT_OFFSET = 3;

    /* The float part, in units of 10^-18, is kept in units of 10^-13 and split into the sum's units by ten
     * thousands. */
    private const float COARSE_PER_LOW = 1E-05f;
    private const int COARSE_PER_UNIT = 10_000;
    private const int COARSE_LOW_SCALE = 100_000;

    /* The sum's digit count where its whole part is 1 or more, and a whole part's place in a mantissa. */
    private const int WHOLE_DIGITS = MANTISSA_DIGIT_COUNT + 1;
    private const int HALF_DIGIT = 5;

    private const float HALF = 0.5f;
    private const float TENTH = 0.1f;

    /* The quadrant code's part for a negative denominator, and its count. u is kept in units of 10^-10. */
    private const int QUADRANT_NEGATIVE = 2;
    private const int QUADRANT_CODES = 4;
    private const float REDUCED_UNIT = 1E-10f;
    private const float TEN = 10f;
    private const float LOW_UNITS = 1E+18f;

    /* atan's series after its first term, by powers of the square. */
    private const float THIRD = -1f / 3f;
    private const float FIFTH = 1f / 5f;
    private const float SEVENTH = -1f / 7f;
    private const float NINTH = 1f / 9f;


    // Internal static methods.
    /* atan(value): NaN for NaN, pi/2 of the value's sign for an infinity, and the value itself at 0 and below
     * 10^-5. */
    internal static ProviderProgram AtanProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        List<ProgramStep> Steps = new();
        (IntProvider Magnitude, IntProvider Exponent) = BuildAngle(GetMagnitude(value),
            (MIN_MANTISSA, 0, null), null, Steps);
        IntProvider ResultSign = If(IsNegative(value), -1, 1);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(IsNaN(value)),
            new DecimalSpecialResult(IsInfinity(value), Mul(ResultSign, HALF_PI), 0),
            ReturnValue(AnyOf(IsZero(value), IsBelow(value.Exponent, LOWEST_EXPONENT)), value)
        }, ResultSign, Magnitude, Exponent, result));
        return new("atan", Steps);
    }

    /* atan2(y, x), the angle of the point (x, y), from -pi to pi: NaN for a NaN; where y is infinite, pi/2 of
     * y's sign, or pi/4 or 3pi/4 where x is infinite too; where x is infinite or y is 0, 0 for a positive x and
     * pi of y's sign for a negative one, +pi for a y of 0; and pi/2 of y's sign for an x of 0. */
    internal static ProviderProgram Atan2Program(DecimalOperand y, DecimalOperand x, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(y, nameof(y));
        ArgumentNullException.ThrowIfNull(x, nameof(x));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        List<ProgramStep> Steps = new();
        (IntProvider Magnitude, IntProvider Exponent) = BuildAngle(GetMagnitude(y), GetMagnitude(x),
            IsNegative(x), Steps);
        IntProvider ResultSign = If(IsNegative(y), -1, 1);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(y), IsNaN(x))),
            new DecimalSpecialResult(AllOf(IsInfinity(y), IsInfinity(x)), Mul(ResultSign,
                If(IsNegative(x), THREE_QUARTER_PI, QUARTER_PI)), If(IsNegative(x), 0, -1)),
            new DecimalSpecialResult(IsInfinity(y), Mul(ResultSign, HALF_PI), 0),
            new DecimalSpecialResult(AnyOf(IsInfinity(x), IsZero(y)), If(IsNegative(x), Mul(ResultSign, PI), 0),
                0),
            new DecimalSpecialResult(IsZero(x), Mul(ResultSign, HALF_PI), 0)
        }, ResultSign, Magnitude, Exponent, result));
        return new("atan2", Steps);
    }


    /* asin(value) = atan2(x, sqrt(1 - x^2)) and acos(value) = atan2(sqrt(1 - x^2), x), the root worked out to
     * about eighteen digits from 1 - x^2 exactly. NaN for NaN and beyond -1 and 1; asin(-1) and asin(1) are
     * -pi/2 and pi/2, and asin is the value itself at 0 and below 10^-5; acos(1) is 0, acos(-1) pi, and acos
     * pi/2 below 10^-9. */
    internal static ProviderProgram AsinProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        List<ProgramStep> Steps = new();
        (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) Magnitude = GetMagnitude(value);
        (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) Cosine = BuildCosine(value, Steps);
        (IntProvider Angle, IntProvider Exponent) Result = BuildAngle(Magnitude, Cosine, null, Steps);
        IntProvider ResultSign = If(IsNegative(value), -1, 1);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(IsOutsideUnit(value)),
            new DecimalSpecialResult(IsUnit(value), Mul(ResultSign, HALF_PI), 0),
            ReturnValue(AnyOf(IsZero(value), IsBelow(value.Exponent, LOWEST_EXPONENT)), value)
        }, ResultSign, Result.Angle, Result.Exponent, result));
        return new("asin", Steps);
    }

    internal static ProviderProgram AcosProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        List<ProgramStep> Steps = new();
        (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) Magnitude = GetMagnitude(value);
        (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) Cosine = BuildCosine(value, Steps);
        (IntProvider Angle, IntProvider Exponent) Result = BuildAngle(Cosine, Magnitude, IsNegative(value), Steps);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(IsOutsideUnit(value)),
            new DecimalSpecialResult(AllOf(IsUnit(value), IsNegative(value)), PI, 0),
            ReturnZero(IsUnit(value)),
            new DecimalSpecialResult(AnyOf(IsZero(value), IsBelow(value.Exponent, LOWEST_COSINE_EXPONENT)),
                HALF_PI, 0)
        }, 1, Result.Angle, Result.Exponent, result));
        return new("acos", Steps);
    }


    // Private static methods.
    /* Whether a value is NaN, an infinity or beyond -1 and 1, and whether it is -1 or 1. */
    private static ProviderPredicate IsOutsideUnit(DecimalOperand value) => AnyOf(IsNaN(value),
        IsAbove(value.Exponent, 0), AllOf(IsEqual(value.Exponent, 0), Not(IsAtMost(Abs(value.Mantissa),
        MIN_MANTISSA))));

    private static ProviderPredicate IsUnit(DecimalOperand value) =>
        AllOf(IsEqual(value.Exponent, 0), IsEqual(Abs(value.Mantissa), MIN_MANTISSA));

    /* The steps which work out c = sqrt(1 - x^2) for a value x from 10^-9 to below 1 in size, and c as an operand
     * of the angle: X's root s, of nine digits, at its exponent, with its share R / (2 s^2), R being the root's
     * residual, which leaves out about R^2 / (8 s^4), below 10^-16 of it. Other values give some c, unused. */
    private static (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) BuildCosine(
        DecimalOperand value, List<ProgramStep> steps)
    {
        Register Kept = new("c.a");
        Register WLow = new("c.w1");
        Register WHigh = new("c.w2");
        Register Halved = new("c.z");
        Register XHigh = new("c.x2");
        Register XLow = new("c.x1");
        IntProvider Exponent = Min(Max(value.Exponent, LOWEST_COSINE_EXPONENT), HIGHEST_COSINE_EXPONENT);

        /* a^2 10^(2e + 2), the square moved right by 2(-e - 1) places from 0 to 16, cut below its last int, and
         * W = 10^18 less it, its low int first; a is kept, since the square reads it twelve times. */
        steps.Add(Assign(Kept, Min(Max(Abs(value.Mantissa), MIN_MANTISSA), MAX_MANTISSA)));
        LimbProduct Square = DecimalBlocks.Square(Score(Kept));
        IntProvider Places = Sub(Mul(-2, Exponent), 2);
        ProviderPredicate IsInFirst = IsAtMost(Places, MANTISSA_DIGIT_COUNT);
        IntProvider SquareHigh = If(IsInFirst, Div(Square.High, Pow(10, Places)), 0);
        IntProvider SquareLow = If(IsInFirst, Add(Mul(Mod(Square.High, Pow(10, Places)),
            Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places))), Div(Square.Low, Pow(10, Places))),
            Div(Square.High, Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT))));
        steps.Add(Assign(WLow, FloorMod(Negate(SquareLow), MANTISSA_LIMIT)));
        IntProvider W0 = Score(WLow);
        steps.Add(Assign(WHigh, Sub(Sub(MANTISSA_LIMIT, SquareHigh), OneIf(IsAbove(W0, 0)))));
        IntProvider W1 = Score(WHigh);

        /* W moved left by 2z places, z = (18 - D) div 2 for its D digits, z being kept. */
        IntProvider Digits = If(IsAtLeast(W1, 1), ByDigits(W1, Count => MANTISSA_DIGIT_COUNT + Count),
            ByDigits(W0, Count => Count));
        steps.Add(Assign(Halved, Div(Sub(ROOT_DIGITS, Digits), 2)));
        IntProvider Half = Score(Halved);
        IntProvider Moved = Mul(Half, 2);
        ProviderPredicate IsShortMove = IsAtMost(Moved, MANTISSA_DIGIT_COUNT);
        steps.Add(Assign(XHigh, If(IsShortMove, Add(Mul(W1, Pow(10, Moved)),
            Div(W0, Pow(10, Sub(MANTISSA_DIGIT_COUNT, Moved)))), Mul(W0, Pow(10,
            Max(Sub(Moved, MANTISSA_DIGIT_COUNT), 0))))));
        steps.Add(Assign(XLow, If(IsShortMove, Mul(Mod(W0, Pow(10, Sub(MANTISSA_DIGIT_COUNT, Moved))),
            Pow(10, Moved)), 0)));
        IntProvider X1 = Score(XHigh);
        IntProvider X0 = Score(XLow);

        /* sqrt(X) 10^(-z - 9) is c, of the exponent -z - 1. */
        (IntProvider Root, IntProvider Residual) = DecimalSquareRoot.BuildIntegerRoot(X1, X0,
            FloatSqrt(FloatAdd(FloatMul(FromInt(X1), (float)MANTISSA_LIMIT), FromInt(X0))), "c", steps);
        return (Root, Sub(-1, Half), FloatDiv(FromInt(Residual), FloatMul(FromInt(Root), FromInt(Root), 2f)));
    }

    /* A value's magnitude as an operand of the angle: its mantissa and exponent, guarded so that special values
     * cannot make the arithmetic fail, and no share. */
    private static (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) GetMagnitude(
        DecimalOperand value) =>
        (Min(Max(Abs(value.Mantissa), MIN_MANTISSA), MAX_MANTISSA), ClampExponent(value.Exponent), null);

    /* The steps which work out the angle of a numerator and a denominator, each a magnitude given as a mantissa
     * of nine digits, its exponent and its share, what it has below its last digit as a part of the mantissa,
     * null for none, the denominator being negative where isDenominatorNegative holds, null where it never is;
     * and the angle's magnitude, rounded, and its exponent. */
    private static (IntProvider Magnitude, IntProvider Exponent) BuildAngle(
        (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) numerator,
        (IntProvider Mantissa, IntProvider Exponent, FloatProvider? Share) denominator,
        ProviderPredicate? isDenominatorNegative, List<ProgramStep> steps)
    {
        Register Quadrant = new("a.w");
        Register Decades = new("a.k");
        Register Tangent = new("a.t");
        Register NumeratorMantissa = new("a.n");
        Register DivisorMantissa = new("a.d");
        Register Shift = new("a.s");
        Register Reduced = new("a.u");
        Register Rest = new("a.g");
        Register FirstSum = new("a.1");
        Register DigitCount = new("a.p");
        Register RoundedMagnitude = new("a.mf");

        /* The quadrant code: 1 where the numerator is the larger, plus 2 for a negative denominator. P and Q are
         * the smaller magnitude and the larger, and k the decades Q's exponent lies above P's. Shares are left
         * out of which is the larger, the formulas holding for a t a little past 1 as well. */
        IntProvider IsNumeratorLarger = OneIf(AnyOf(Not(IsAtMost(numerator.Exponent, denominator.Exponent)),
            AllOf(IsEqual(numerator.Exponent, denominator.Exponent),
                Not(IsAtMost(numerator.Mantissa, denominator.Mantissa)))));
        steps.Add(Assign(Quadrant, (isDenominatorNegative == null) ? IsNumeratorLarger
            : Add(IsNumeratorLarger, Mul(QUADRANT_NEGATIVE, OneIf(isDenominatorNegative)))));
        IntProvider Code = Score(Quadrant);
        ProviderPredicate IsSwapped = IsEqual(Mod(Code, QUADRANT_NEGATIVE), 1);
        IntProvider SmallMantissa = If(IsSwapped, denominator.Mantissa, numerator.Mantissa);
        IntProvider LargeMantissa = If(IsSwapped, numerator.Mantissa, denominator.Mantissa);
        steps.Add(Assign(Decades, Sub(If(IsSwapped, numerator.Exponent, denominator.Exponent),
            If(IsSwapped, denominator.Exponent, numerator.Exponent))));
        IntProvider K = Score(Decades);
        IntProvider NearK = Min(K, NEAREST_DECADES);
        IntProvider PlacesPower = Pow(10, Add(NearK, 1));

        /* j, the nearest tenth to t: from t in float for k of 0 and 1, exactly for k = 2, where it is 1 only
         * where P is 5Q or more, since a float t could round up to 1/20 from just below it, and 0 from three
         * decades apart on. */
        FloatProvider MantissaRatio = FloatDiv(FromInt(SmallMantissa), FromInt(LargeMantissa));
        steps.Add(Assign(DecimalTables.INDEX, If(IsBelow(K, NEAREST_DECADES), Min(FromFloat(FloatFloor(FloatAdd(
            FloatMul(MantissaRatio, FloatIf(IsEqual(K, 0), TEN, 1f)), HALF))), DecimalTables.ARCTANGENT_STEPS),
            If(IsEqual(K, NEAREST_DECADES), OneIf(IsAtLeast(Div(SmallMantissa, 5), LargeMantissa)), 0))));
        IntProvider J = Score(DecimalTables.INDEX);
        ProviderPredicate IsFirstStep = IsEqual(J, 0);
        ProviderPredicate IsDirect = AllOf(IsEqual(Code, 0), IsFirstStep);

        /* For j from 1, u's numerator in units of Q's last digit, as an int T: N = T / 10 for k of 0 and 1, and
         * T / 100 for k = 2, where j is 1 only where P is 5Q or more, so that T, from -5Q to 0, has nine digits
         * at most. At j = 0, N is P. */
        steps.Add(Assign(Tangent, If(IsFirstStep, 0, If(IsEqual(K, 0),
            Sub(Mul(Sub(SmallMantissa, Mul(J, Div(LargeMantissa, 10))), 10), Mul(J, Mod(LargeMantissa, 10))),
            If(IsEqual(K, 1), Sub(SmallMantissa, Mul(J, LargeMantissa)),
                Sub(SmallMantissa, Mul(10, J, LargeMantissa)))))));
        IntProvider T = Score(Tangent);
        IntProvider TDigits = ByDigits(Abs(T), Digits => Digits);
        steps.Add(Assign(NumeratorMantissa, If(IsFirstStep, SmallMantissa,
            Mul(Abs(T), Pow(10, Sub(MANTISSA_DIGIT_COUNT, TDigits))))));
        IntProvider NumeratorExponent = If(IsFirstStep, Negate(K),
            Sub(TDigits, Add(WHOLE_DIGITS, OneIf(IsEqual(K, NEAREST_DECADES)))));

        /* The denominator D = Q + t_j P, an int of up to ten digits, kept whole, and its fraction, below 1; its
         * mantissa is the int, or a tenth of it where it has ten digits. */
        steps.Add(Assign(DivisorMantissa, Add(LargeMantissa, Mul(J, Div(SmallMantissa, PlacesPower)),
            Div(Mul(J, Mod(SmallMantissa, PlacesPower)), PlacesPower))));
        IntProvider DivisorWhole = Score(DivisorMantissa);
        FloatProvider DivisorFraction = FloatDiv(FromInt(Mod(Mul(J, Mod(SmallMantissa, PlacesPower)), PlacesPower)),
            FromInt(PlacesPower));
        ProviderPredicate IsDivisorLong = IsAtLeast(DivisorWhole, MANTISSA_LIMIT);
        IntProvider Divisor = If(IsDivisorLong, Div(DivisorWhole, 10), DivisorWhole);
        LongDivision Division = DivideNineDigits(Score(NumeratorMantissa), Divisor, "a");
        steps.AddRange(Division.Steps);
        IntProvider Q0 = Division.Quotient;
        IntProvider QuotientExponent = Sub(NumeratorExponent, OneIf(IsDivisorLong));

        /* The quotient Q0 is in units of 10^(S - 15); u, to 10^-10, of its sign, is kept for the series. */
        steps.Add(Assign(Shift, Max(Min(Add(Sub(QuotientExponent, If(Division.IsNumeratorLarger,
            MANTISSA_EXPONENT, MANTISSA_DIGIT_COUNT)), SHIFT_OFFSET), HIGHEST_SHIFT), LOWEST_SHIFT)));
        IntProvider S = Score(Shift);
        IntProvider USign = If(IsFirstStep, 1, Sign(T));
        steps.Add(Assign(Reduced, Mul(USign, Div(Q0, Pow(10, Min(Sub(HIGHEST_SHIFT, S), MANTISSA_DIGIT_COUNT))))));
        FloatProvider U = FloatMul(FromInt(Score(Reduced)), REDUCED_UNIT);

        /* D's fraction is its share. The operands' shares move t by a share of its own, sigma, P's less Q's, and
         * the angle by sigma t / (1 + t^2): the direct angle t (1 + sigma)(1 + r) takes it in as a share of the
         * divisor, -sigma, D's own being 0 there, and leaves out about 2/3 sigma t^3. */
        FloatProvider DivisorShare = FloatIf(IsDivisorLong, FloatDiv(FloatAdd(FromInt(Mod(DivisorWhole, 10)),
            DivisorFraction), FloatMul(FromInt(Divisor), TEN)), FloatDiv(DivisorFraction, FromInt(Divisor)));
        FloatProvider? TangentShare = Choose(IsSwapped, GetDifference(denominator.Share, numerator.Share),
            GetDifference(numerator.Share, denominator.Share));
        if (TangentShare != null)
        {
            DivisorShare = FloatIf(IsDirect, GetDifference(denominator.Share, numerator.Share)!, DivisorShare);
        }
        CorrectedQuotient Quotient = BuildCorrection(Division, Divisor, null, DivisorShare, GetSeriesRest(U),
            IsDirect, "a", steps);
        (IntProvider DirectMagnitude, IntProvider DirectExponent) = BuildRoundedQuotient(Quotient,
            QuotientExponent, "a", steps);

        /* Elsewhere u in units of 10^-18: its part from 10^-9 up exactly, and the rest, with the float part, in
         * float. */
        ProviderPredicate IsHighShift = IsAtLeast(S, HIGH_SHIFT_LIMIT);
        IntProvider QuotientHigh = If(IsHighShift, Div(Q0, Pow(10, Sub(DIGIT_SHIFT, S))), 0);
        IntProvider QuotientLow = If(IsHighShift, Mul(Mod(Q0, Pow(10, Sub(DIGIT_SHIFT, S))),
            Pow(10, Add(S, LOW_SHIFT_OFFSET))), Div(Q0, Pow(10, Min(Sub(-LOW_SHIFT_OFFSET, S),
            MANTISSA_DIGIT_COUNT))));
        IntProvider CorrectionPart = If(IsDirect, 0, If(IsAtLeast(S, 0), Mul(Quotient.Thousandths, Pow(10, S)),
            Div(Quotient.Thousandths, Pow(10, Min(Negate(S), MANTISSA_DIGIT_COUNT)))));
        FloatProvider SeriesRest = FloatMul(U, GetSeriesRest(U));
        if (TangentShare != null)
        {
            /* t / (1 + t^2) = (t_j + u)(1 - t_j u) / ((1 + t_j^2)(1 + u^2)). */
            FloatProvider Step = FloatMul(FromInt(J), TENTH);
            SeriesRest = FloatAdd(SeriesRest, FloatDiv(FloatMul(TangentShare, FloatAdd(Step, U),
                FloatSub(1f, FloatMul(Step, U))), FloatMul(FloatAdd(1f, FloatMul(Step, Step)),
                FloatAdd(1f, FloatMul(U, U)))));
        }

        /* n pi/2 + s (atan(t_j) + atan(u)): n 0, 1, 2 and 1 for the codes 0 to 3, s -1 for 1 and 2. The float
         * part is one int of 10^-13. */
        ProviderPredicate IsHalfTurn = IsEqual(Code, QUADRANT_NEGATIVE);
        IntProvider TangentSign = If(AnyOf(IsSwapped, IsHalfTurn), If(IsEqual(Code, QUADRANT_CODES - 1), 1, -1),
            1);
        IntProvider Whole = If(IsSwapped, 1, If(IsHalfTurn, PI_WHOLE, 0));
        IntProvider FirstPart = If(IsSwapped, DecimalTrigonometry.HALF_PI_FIRST, If(IsHalfTurn, PI_FIRST, 0));
        IntProvider SecondPart = If(IsSwapped, DecimalTrigonometry.HALF_PI_SECOND, If(IsHalfTurn, PI_SECOND, 0));
        steps.Add(Assign(Rest, FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(TangentSign), FloatAdd(
            FromInt(Lookup(DecimalTables.ARCTANGENT_LOWS)), FromInt(Mul(USign, Add(QuotientLow, CorrectionPart))),
            FloatMul(SeriesRest, LOW_UNITS)), COARSE_PER_LOW), HALF)))));
        IntProvider RestUnits = Score(Rest);
        IntProvider SecondSum = Add(SecondPart, Mul(FloorMod(RestUnits, COARSE_PER_UNIT), COARSE_LOW_SCALE));
        steps.Add(Assign(FirstSum, Add(FirstPart, Mul(TangentSign, Add(Lookup(DecimalTables.ARCTANGENTS),
            Mul(USign, QuotientHigh))), FloorDiv(RestUnits, COARSE_PER_UNIT),
            FloorDiv(SecondSum, MANTISSA_LIMIT))));
        IntProvider WholeSum = Add(Whole, FloorDiv(Score(FirstSum), MANTISSA_LIMIT));
        IntProvider First = FloorMod(Score(FirstSum), MANTISSA_LIMIT);
        IntProvider Second = FloorMod(SecondSum, MANTISSA_LIMIT);

        /* Rounded half up to nine digits: those of the whole part and the eight after it, or nine from the first
         * int's first digit on. */
        steps.Add(Assign(DigitCount, If(IsAtLeast(WholeSum, 1), WHOLE_DIGITS, ByDigits(First, Digits => Digits))));
        IntProvider Digits = Score(DigitCount);
        steps.Add(Assign(RoundedMagnitude, If(IsAtLeast(Digits, WHOLE_DIGITS), Add(Mul(WholeSum, MIN_MANTISSA),
            Div(First, 10), OneIf(IsAtLeast(Mod(First, 10), HALF_DIGIT))),
            Add(Mul(First, Pow(10, Sub(MANTISSA_DIGIT_COUNT, Digits))), Div(Second, Pow(10, Digits)),
                OneIf(IsAtLeast(Mod(Second, Pow(10, Digits)), Mul(HALF_DIGIT, Pow(10, Sub(Digits, 1)))))))));
        return (If(IsDirect, DirectMagnitude, Score(RoundedMagnitude)),
            If(IsDirect, DirectExponent, Sub(Digits, WHOLE_DIGITS)));
    }

    /* -x^2/3 + x^4/5 - x^6/7 + x^8/9, by which atan x is x times one more. */
    private static FloatProvider GetSeriesRest(FloatProvider value)
    {
        FloatProvider Square = FloatMul(value, value);
        return FloatMul(Square, FloatAdd(THIRD, FloatMul(Square, FloatAdd(FIFTH, FloatMul(Square,
            FloatAdd(SEVENTH, FloatMul(Square, NINTH)))))));
    }

    /* One of two shares, null where both are. */
    private static FloatProvider? Choose(ProviderPredicate condition, FloatProvider? onTrue, FloatProvider? onFalse)
    {
        if ((onTrue == null) && (onFalse == null))
        {
            return null;
        }
        return FloatIf(condition, onTrue ?? 0f, onFalse ?? 0f);
    }

    /* One share less another, null where both are null. */
    private static FloatProvider? GetDifference(FloatProvider? minuend, FloatProvider? subtrahend)
    {
        if (subtrahend == null)
        {
            return minuend;
        }
        return (minuend == null) ? FloatMul(subtrahend, -1f) : FloatSub(minuend, subtrahend);
    }
}
