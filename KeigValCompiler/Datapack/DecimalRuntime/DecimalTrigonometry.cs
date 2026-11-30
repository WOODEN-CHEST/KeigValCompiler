using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Sin, Cos and Tan as programs, of an angle in radians below 10^9 in size, each within one unit in the last
 * place, and exact at 0. The angle's magnitude x is reduced by its nearest whole number k of quarter turns,
 * exactly, to r = x - k pi/2, of at most pi/4 in size, from whose sine and cosine the result comes as k says:
 *     sin x = sin r, cos r, -sin r, -cos r   for k mod 4 = 0, 1, 2, 3,
 * cos x being sin(x + pi/2), and tan x = sin r / cos r for an even k and -cos r / sin r for an odd one. Of the
 * decimals of nine digits below 10^9, 534,483,448 has the reduced angle nearest 0 for its k, 5.2 * 10^-10, and
 * 65,740,890.9 the nearest of all, 3.6 * 10^-10, so r is worked out to 10^-27, and its sine near 0 keeps every
 * digit.
 *
 * With r as j steps of a table and h, of at most half a step, sin|r| and cos|r| are both A cos h + B sin h, A
 * and B being sin and cos at j steps, or cos and -sin:
 *     A + B h - A h^2/2 - B h^3/6 + A h^4/24 + B h^5/120 - A h^6/720 - B h^7/5040,
 * the next term, left out, being below 10^-3 of a unit in the last place for DecimalTables' steps of 0.143. A,
 * which the tables hold to 10^-18, B h, from h's nine digits from 10^-9 down, and A h^2/2, from those digits'
 * half square to 10^-11, are summed exactly in ints; the series after them and what the two products leave, at
 * most about 6 * 10^-5, in float, kept as an int of 10^-13. At 0 steps the sine is h itself, kept to 10^-27. */
internal static class DecimalTrigonometry
{
    // Static fields.
    /* pi/2 = 1.570796326 794896619 231321691 6397514..., as three ints of nine digits after the point and the
     * rest in units of the last of them, as a float: k pi/2 for k below 6.4 * 10^8 is then off by less than
     * 10^-25, below 3 * 10^-16 of the smallest reduced angle. The test project checks the four against their
     * definition. */
    internal const int HALF_PI_FIRST = 570_796_326;
    internal const int HALF_PI_SECOND = 794_896_619;
    internal const int HALF_PI_THIRD = 231_321_691;
    internal const float HALF_PI_REST = 0.63975144f;

    /* 2/pi to thirteen digits, as an int of nine after the point and one of the next four, rounded, from which
     * k comes: m 2/pi 10^9 is worked out to within 2.3 * 10^4 of its last unit, so k is the nearest whole
     * number of quarter turns, but where the angle is within 2.3 * 10^-5 quarter turns of halfway between two,
     * or within 1.4 * 10^-4 below 10^5, where either will do: r is then at most 2.2 * 10^-4 past pi/4, and the
     * tables reach 1.1 * 10^-3 past it. */
    internal const int TWO_OVER_PI_FIRST = 636_619_772;
    internal const int TWO_OVER_PI_SECOND = 3_676;

    /* The series' coefficients after A h^2/2, those of sin h - h and cos h - 1, each times 10^-9 for the units
     * the series is worked out in. The test project checks them. */
    internal const float SINE_THIRD = -1.6666667E-10f;
    internal const float COSINE_FOURTH = 4.1666667E-11f;
    internal const float SINE_FIFTH = 8.333333E-12f;
    internal const float COSINE_SIXTH = -1.3888889E-12f;
    internal const float SINE_SEVENTH = -1.984127E-13f;

    /* And those of sinh h - h and cosh h - 1, for DecimalHyperbolic, all of them positive. */
    internal const float HYPERBOLIC_THIRD = 1.6666667E-10f;
    internal const float HYPERBOLIC_FOURTH = 4.1666667E-11f;
    internal const float HYPERBOLIC_FIFTH = 8.333333E-12f;
    internal const float HYPERBOLIC_SIXTH = 1.3888889E-12f;
    internal const float HYPERBOLIC_SEVENTH = 1.984127E-13f;

    /* The angles worked out, from 10^-5 to below 10^9: below 10^-5 an angle is its own sine and its own
     * tangent, and its cosine is 1, to the nearest decimal of nine digits, the next terms being below 0.04 of a
     * unit. */
    private const int LOWEST_EXPONENT = -5;
    private const int HIGHEST_EXPONENT = MANTISSA_EXPONENT;
    private const int QUADRANTS = 4;
    private const int HALF_TURN_QUADRANTS = 2;

    /* L, what m 2/pi 10^9 holds below A, decides k only for an angle of at most three places after the point,
     * from 10^5 up; below that, leaving it out moves the angle by less than 1.4 * 10^-4 quarter turns. 2/pi's
     * next four digits multiply m's first five. */
    private const int LAST_EXACT_TURN_PLACES = 3;
    private const int TWO_OVER_PI_SECOND_SCALE = 10_000;

    /* Fewer quarter turns than this, as any angle below about 15,700 has, are multiplied by ProductBySmall. */
    private const int FEW_TURNS = 10_000;

    /* h1^2/2, of h's first int, is kept in units of 10^-11, H1^2 / (2 * 10^7), and A by it is worked out in
     * units of 10^-20; both split their operands at 10^5. With |H1| = P 10^5 + Q, H1^2 / (2 * 10^7) is
     * P^2 500 + P Q / 100 + Q^2 / (2 * 10^7). With A = a1 10^5 + a0 and h1^2/2 = s1 10^5 + s0, A h1^2/2 is
     * a1 s1 10^10, in tens of 10^-20 the sum's high int's, plus (a1 s0 + a0 s1) 10^5, in millions of 10^-15
     * the high int's and the rest in thousands of 10^-18, plus a0 s0, in hundredths of 10^-18. */
    private const int SQUARE_SPLIT = 100_000;
    private const int UPPER_SQUARE_SCALE = 500;
    private const int CROSS_DIVISOR = 100;
    private const float CROSS_REST_SCALE = 0.01f;
    private const float LOWER_SQUARE_SCALE = 5E-08f;
    private const int UPPERS_PER_UNIT = 10;
    private const int UPPERS_LOW_SCALE = 100_000_000;
    private const int MIDDLES_PER_UNIT = 1_000_000;
    private const int MIDDLES_LOW_SCALE = 1_000;
    private const float NEGATIVE_LOWERS_SCALE = -0.01f;
    private const float NEGATIVE_PER_LOW_UNIT = -1E-18f;
    private const float LOWERS_SCALE = 0.01f;
    private const float PER_LOW_UNIT = 1E-18f;

    /* The core's float part is kept as one int in units of 10^-13, split into the sum's units by ten thousands;
     * a sine at 0 steps of h below 2 * 10^-3, whose float part is below 1.4 * 10^-9, keeps it in units of
     * 10^-18. */
    private const float COARSE_PER_LOW = 1E-05f;
    private const int COARSE_PER_UNIT = 10_000;
    private const int COARSE_LOW_SCALE = 100_000;
    private const int FINE_REST_LIMIT = 2_000_000;

    /* The digits of a fixed point value of three ints after the point, and the result's exponent from them: a
     * value of D digits in units of 10^-27 has the exponent D - 28, and one from 0.1 up to 1 has 27 digits. */
    private const int TWO_INTS_OF_DIGITS = 2 * MANTISSA_DIGIT_COUNT;
    private const int FIXED_POINT_DIGITS = 3 * MANTISSA_DIGIT_COUNT;
    private const int FIXED_POINT_EXPONENT_OFFSET = FIXED_POINT_DIGITS + 1;
    private const int HALF_DIGIT = 5;

    private const float HALF = 0.5f;
    private const float PER_UNIT = 1E-09f;


    // Internal static methods.
    /* sin(value), cos(value) and tan(value), each of DecimalTables' tables. */
    internal static ProviderProgram SinProgram(DecimalOperand value, DecimalRegisters result) =>
        BuildSineOrCosine(DecimalTables.TRIGONOMETRY, value, false, result);

    internal static ProviderProgram CosProgram(DecimalOperand value, DecimalRegisters result) =>
        BuildSineOrCosine(DecimalTables.TRIGONOMETRY, value, true, result);

    internal static ProviderProgram TanProgram(DecimalOperand value, DecimalRegisters result) =>
        BuildTangent(DecimalTables.TRIGONOMETRY, value, result);

    /* The sine or cosine of the tables given. NaN for NaN, for an infinity and for an angle of 10^9 or more in
     * size; at 0, and below 10^-5, the angle itself or 1. */
    internal static ProviderProgram BuildSineOrCosine(TrigonometricTables tables, DecimalOperand value,
        bool isCosine, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(tables, nameof(tables));
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register First = new("s.a");
        Register Second = new("s.b");
        List<ProgramStep> Steps = new();
        (IntProvider Turns, IntProvider[] Magnitude, ProviderPredicate IsReducedNegative) =
            BuildReduction(value, Steps);
        (IntProvider TableSteps, IntProvider[] Remainder, IntProvider HalfSquare) =
            BuildTableSteps(tables, Magnitude, Steps);

        /* An even quadrant wants sin|r|, with A and B the tables' sine and cosine, and an odd one cos|r|, with
         * the cosine and minus the sine; a cosine's quadrant is one on from its angle's. */
        IntProvider Quadrant = isCosine ? Add(Turns, 1) : Turns;
        ProviderPredicate IsSineLike = IsEqual(Mod(Quadrant, HALF_TURN_QUADRANTS), 0);
        Steps.Add(Assign(First, If(IsSineLike, Lookup(tables.Sines), Lookup(tables.Cosines))));
        Steps.Add(Assign(Second, If(IsSineLike, Lookup(tables.Cosines), Negate(Lookup(tables.Sines)))));
        IntProvider[] Sum = BuildCore(Score(First), If(IsSineLike, Lookup(tables.SineLows),
            Lookup(tables.CosineLows)), Score(Second), If(IsSineLike, Lookup(tables.CosineLows),
            Negate(Lookup(tables.SineLows))), Remainder, HalfSquare, AllOf(IsSineLike, IsEqual(TableSteps, 0)),
            false, "s", Steps);
        (IntProvider Rounded, IntProvider Exponent) = BuildRounding(Sum, Steps);

        /* Negative in the second half turn, for a negative r where it is a sine, and for Sin of a negative
         * angle. */
        IntProvider ResultSign = Mul(If(IsBelow(Mod(Quadrant, QUADRANTS), HALF_TURN_QUADRANTS), 1, -1),
            If(AllOf(IsSineLike, IsReducedNegative), -1, 1), isCosine ? 1 : If(IsNegative(value), -1, 1));
        ProviderPredicate IsNearZero = AnyOf(IsZero(value), IsBelow(value.Exponent, LOWEST_EXPONENT));
        DecimalSpecialResult NearZero = isCosine ? ReturnOne(IsNearZero) : ReturnValue(IsNearZero, value);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(value), IsAbove(value.Exponent, HIGHEST_EXPONENT))),
            NearZero
        }, ResultSign, Rounded, Exponent, result));
        return new(isCosine ? "cos" : "sin", Steps);
    }

    /* The tangent of the tables given: sin|r| and cos|r|, each summed as Sin and Cos sum it, are divided by
     * DecimalBlocks.BuildQuotient, from their first nine digits and the rest of each, as Log(x, base) divides
     * its logarithms. NaN for NaN, for an infinity and for an angle of 10^9 or
     * more in size; at 0, and below 10^-5, the angle itself. */
    internal static ProviderProgram BuildTangent(TrigonometricTables tables, DecimalOperand value,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(tables, nameof(tables));
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Sine = new("s.a");
        Register Cosine = new("s.b");
        Register SineDigits = new("s.p");
        Register Numerator = new("q.n");
        Register Divisor = new("q.d");
        List<ProgramStep> Steps = new();
        (IntProvider Turns, IntProvider[] Magnitude, ProviderPredicate IsReducedNegative) =
            BuildReduction(value, Steps);
        (IntProvider TableSteps, IntProvider[] Remainder, IntProvider HalfSquare) =
            BuildTableSteps(tables, Magnitude, Steps);

        /* sin|r| = S cos h + C sin h and cos|r| = C cos h - S sin h, of the tables' sine S and cosine C. */
        Steps.Add(Assign(Sine, Lookup(tables.Sines)));
        Steps.Add(Assign(Cosine, Lookup(tables.Cosines)));
        IntProvider[] SineSum = BuildCore(Score(Sine), Lookup(tables.SineLows), Score(Cosine),
            Lookup(tables.CosineLows), Remainder, HalfSquare, IsEqual(TableSteps, 0), false, "s", Steps);
        IntProvider[] CosineSum = BuildCore(Score(Cosine), Lookup(tables.CosineLows), Negate(Score(Sine)),
            Negate(Lookup(tables.SineLows)), Remainder, HalfSquare, null, false, "c", Steps);

        /* Each as its first nine digits and what is left in units of the last of them: sin|r| by its digit
         * count, and cos|r|, at least 0.7, as its first int, or as 10^8 with a digit more where that is 10^9,
         * which only 1 itself gives. */
        IntProvider SineDigitCount = BuildDigitCount(SineSum, SineDigits, Steps);
        (IntProvider SineMantissa, FloatProvider SineFraction) = GetLeadingDigits(SineSum, SineDigitCount);
        ProviderPredicate IsCosineOne = IsAtLeast(CosineSum[0], MANTISSA_LIMIT);
        IntProvider CosineMantissa = If(IsCosineOne, MIN_MANTISSA, CosineSum[0]);
        FloatProvider CosineFraction = FloatIf(IsCosineOne, 0f, FloatMul(FromInt(CosineSum[1]), PER_UNIT));
        IntProvider CosineDigitCount = Add(FIXED_POINT_DIGITS, OneIf(IsCosineOne));

        /* tan|r| for an even k, and cot|r| for an odd one. */
        ProviderPredicate IsTangent = IsEqual(Mod(Turns, HALF_TURN_QUADRANTS), 0);
        Steps.Add(Assign(Numerator, If(IsTangent, SineMantissa, CosineMantissa)));
        Steps.Add(Assign(Divisor, If(IsTangent, CosineMantissa, SineMantissa)));
        IntProvider NumeratorMantissa = Score(Numerator);
        IntProvider DivisorMantissa = Score(Divisor);
        FloatProvider NumeratorShare = FloatDiv(FloatIf(IsTangent, SineFraction, CosineFraction),
            FromInt(NumeratorMantissa));
        FloatProvider DivisorShare = FloatDiv(FloatIf(IsTangent, CosineFraction, SineFraction),
            FromInt(DivisorMantissa));

        /* A value of D digits in units of 10^-27 is its first nine digits times 10^(D - 9), so the quotient's
         * exponent is the digit counts' difference. */
        IntProvider DigitDifference = Sub(SineDigitCount, CosineDigitCount);
        (IntProvider Rounded, IntProvider Exponent) = BuildQuotient(NumeratorMantissa, NumeratorShare,
            DivisorMantissa, DivisorShare, If(IsTangent, DigitDifference, Negate(DigitDifference)), "q", Steps);

        /* Negative for a negative r, for an odd k and for a negative angle. */
        IntProvider ResultSign = Mul(If(IsReducedNegative, -1, 1), If(IsTangent, 1, -1),
            If(IsNegative(value), -1, 1));
        ProviderPredicate IsNearZero = AnyOf(IsZero(value), IsBelow(value.Exponent, LOWEST_EXPONENT));
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(value), IsAbove(value.Exponent, HIGHEST_EXPONENT))),
            ReturnValue(IsNearZero, value)
        }, ResultSign, Rounded, Exponent, result));
        return new("tan", Steps);
    }


    /* The steps which keep h, given as three ints, of 10^-9, 10^-18 and 10^-27, the first of h's sign and the
     * others never negative; and h, its first two ints read from where they are kept, and h1^2/2, of h's first
     * int alone, to the nearest 10^-11. h's first two are kept, since the products read each limb of the first
     * three times and the series reads both several times more, the second only where isSecondKept does not
     * say that it is a cheap read of a register already. The registers are s.h1, s.h2 and s.hh. */
    internal static (IntProvider[] Remainder, IntProvider HalfSquare) BuildRemainder(IntProvider first,
        IntProvider second, IntProvider third, bool isSecondKept, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(first, nameof(first));
        ArgumentNullException.ThrowIfNull(second, nameof(second));
        ArgumentNullException.ThrowIfNull(third, nameof(third));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        Register First = new("s.h1");
        Register Second = new("s.h2");
        Register HalfSquare = new("s.hh");
        steps.Add(Assign(First, first));
        if (!isSecondKept)
        {
            steps.Add(Assign(Second, second));
        }
        IntProvider Magnitude = Abs(Score(First));
        IntProvider Upper = Div(Magnitude, SQUARE_SPLIT);
        IntProvider Lower = Mod(Magnitude, SQUARE_SPLIT);
        IntProvider Cross = Mul(Upper, Lower);
        steps.Add(Assign(HalfSquare, Add(Mul(Upper, Upper, UPPER_SQUARE_SCALE), Div(Cross, CROSS_DIVISOR),
            FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(Mod(Cross, CROSS_DIVISOR)), CROSS_REST_SCALE),
            FloatMul(FromInt(Lower), FromInt(Lower), LOWER_SQUARE_SCALE), HALF))))));
        return (new IntProvider[] { Score(First), isSecondKept ? second : Score(Second), third },
            Score(HalfSquare));
    }

    /* The steps which sum A cos h + B sin h, or A cosh h + B sinh h where isHyperbolic holds, A and B each
     * given as its int in units of 10^-9, A's from 0 and B's from -10^9, each up to 1.08 * 10^9, below the 2^30
     * Product takes, and its digits below that, in units of 10^-18, from -5 * 10^8 up to 10^9, and h and h1^2/2
     * as BuildRemainder gives them; and the sum, as an int in units of 10^-9 which may reach 1.1 * 10^9, and
     * two ints of nine digits after it, of 10^-18 and 10^-27. Where isTiny holds, A is 0 and B is 1, and B h is
     * then h itself, all three of its ints; it is null for a sum which never is. The registers are named after
     * the prefix given. */
    internal static IntProvider[] BuildCore(IntProvider aHigh, IntProvider aLow, IntProvider bHigh,
        IntProvider bLow, IntProvider[] remainder, IntProvider halfSquare, ProviderPredicate? isTiny,
        bool isHyperbolic, string prefix, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(aHigh, nameof(aHigh));
        ArgumentNullException.ThrowIfNull(aLow, nameof(aLow));
        ArgumentNullException.ThrowIfNull(bHigh, nameof(bHigh));
        ArgumentNullException.ThrowIfNull(bLow, nameof(bLow));
        ArgumentNullException.ThrowIfNull(remainder, nameof(remainder));
        ArgumentNullException.ThrowIfNull(halfSquare, nameof(halfSquare));
        ArgumentNullException.ThrowIfNull(prefix, nameof(prefix));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        Register Rest = new(prefix + ".g");
        Register SecondSum = new(prefix + ".2");
        Register FirstSum = new(prefix + ".1");
        IntProvider H1 = remainder[0];
        IntProvider H2 = remainder[1];

        /* The exact parts: B by h's nine digits from 10^-9 down, and A by h1^2/2 but for its smallest partial
         * product, whose parts from 10^-9 and from 10^-18 up go to the ints they fall in. */
        LimbProduct Linear = Product(Abs(bHigh), Abs(H1));
        IntProvider LinearSign = Mul(Sign(bHigh), Sign(H1));
        IntProvider AUpper = Div(aHigh, SQUARE_SPLIT);
        IntProvider ALower = Mod(aHigh, SQUARE_SPLIT);
        IntProvider SquareUpper = Div(halfSquare, SQUARE_SPLIT);
        IntProvider SquareLower = Mod(halfSquare, SQUARE_SPLIT);
        IntProvider Uppers = Mul(AUpper, SquareUpper);
        IntProvider Middles = Add(Mul(AUpper, SquareLower), Mul(ALower, SquareUpper));
        IntProvider LeadingHigh = Add(Div(Uppers, UPPERS_PER_UNIT), Div(Middles, MIDDLES_PER_UNIT));
        IntProvider LeadingLow = Mul(Mod(Uppers, UPPERS_PER_UNIT), UPPERS_LOW_SCALE);

        /* The rest, in units of 10^-18: B h's part below 10^-9; A h1^2/2's parts below 10^-18 in ints; B by h's
         * digits from 10^-18 down, but where they are summed exactly; B's low digits by h; A by h1 h2, the rest
         * of h^2/2 from 10^-27 up; and the series after A h^2/2, of h in units of 10^-9, U, and in units of 1,
         * H, and of A's and B's ints, the units being in the coefficients. A's low digits by h^2/2, below
         * 2 * 10^-12, are left out. */
        FloatProvider U = FloatAdd(FromInt(H1), FloatMul(FromInt(H2), PER_UNIT));
        FloatProvider H = FloatMul(U, PER_UNIT);
        FloatProvider A = FromInt(aHigh);
        FloatProvider B = FromInt(bHigh);
        FloatProvider Series = isHyperbolic
            ? FloatMul(U, U, H, FloatAdd(FloatMul(B, HYPERBOLIC_THIRD), FloatMul(H, FloatAdd(FloatMul(A,
                HYPERBOLIC_FOURTH), FloatMul(H, FloatAdd(FloatMul(B, HYPERBOLIC_FIFTH), FloatMul(H, FloatAdd(
                FloatMul(A, HYPERBOLIC_SIXTH), FloatMul(H, B, HYPERBOLIC_SEVENTH)))))))))
            : FloatMul(U, U, H, FloatAdd(FloatMul(B, SINE_THIRD), FloatMul(H, FloatAdd(FloatMul(A,
                COSINE_FOURTH), FloatMul(H, FloatAdd(FloatMul(B, SINE_FIFTH), FloatMul(H, FloatAdd(
                FloatMul(A, COSINE_SIXTH), FloatMul(H, B, SINE_SEVENTH)))))))));
        FloatProvider ByLowDigits = FloatMul(B, FromInt(H2), PER_UNIT);
        IntProvider MiddlesLow = Mul(Mod(Middles, MIDDLES_PER_UNIT), MIDDLES_LOW_SCALE);
        FloatProvider RestValue = FloatAdd(FromInt(Mul(LinearSign, Linear.Low)),
            FromInt(isHyperbolic ? MiddlesLow : Negate(MiddlesLow)),
            FloatMul(FromInt(ALower), FromInt(SquareLower),
                isHyperbolic ? LOWERS_SCALE : NEGATIVE_LOWERS_SCALE),
            (isTiny == null) ? ByLowDigits : FloatIf(isTiny, 0f, ByLowDigits), FloatMul(FromInt(bLow), H),
            FloatMul(A, FromInt(H1), FromInt(H2), isHyperbolic ? PER_LOW_UNIT : NEGATIVE_PER_LOW_UNIT), Series);

        /* The rest as one int, of 10^-13, or of 10^-18 where it is a small h's own, split into the sums. */
        ProviderPredicate? IsFine = (isTiny == null) ? null : AllOf(isTiny, IsBelow(H1, FINE_REST_LIMIT));
        IntProvider Coarse = FromFloat(FloatFloor(FloatAdd(FloatMul(RestValue, COARSE_PER_LOW), HALF)));
        steps.Add(Assign(Rest, (IsFine == null) ? Coarse
            : If(IsFine, FromFloat(FloatFloor(FloatAdd(RestValue, HALF))), Coarse)));
        IntProvider RestUnits = Score(Rest);
        IntProvider CoarseHigh = FloorDiv(RestUnits, COARSE_PER_UNIT);
        IntProvider CoarseLow = Mul(FloorMod(RestUnits, COARSE_PER_UNIT), COARSE_LOW_SCALE);
        IntProvider RestHigh = (IsFine == null) ? CoarseHigh
            : If(IsFine, FloorDiv(RestUnits, MANTISSA_LIMIT), CoarseHigh);
        IntProvider RestLow = (IsFine == null) ? CoarseLow
            : If(IsFine, FloorMod(RestUnits, MANTISSA_LIMIT), CoarseLow);

        /* A hyperbolic sum adds A h1^2/2 rather than taking it away, so its low part goes in less a unit of the
         * high int, which keeps the low sum inside int. */
        IntProvider SecondTerms = Add(aLow, RestLow,
            isHyperbolic ? Sub(LeadingLow, MANTISSA_LIMIT) : Negate(LeadingLow));
        steps.Add(Assign(SecondSum, (isTiny == null) ? SecondTerms : Add(SecondTerms, If(isTiny, H2, 0))));
        steps.Add(Assign(FirstSum, Add(aHigh, Mul(LinearSign, Linear.High),
            isHyperbolic ? Add(LeadingHigh, 1) : Negate(LeadingHigh), RestHigh,
            FloorDiv(Score(SecondSum), MANTISSA_LIMIT))));
        return new IntProvider[]
        {
            Score(FirstSum), FloorMod(Score(SecondSum), MANTISSA_LIMIT),
            (isTiny == null) ? 0 : If(isTiny, remainder[2], 0)
        };
    }

    /* The step which counts the digits of a sum of an int in units of 10^-9, which may reach 10^9, and two
     * after it, as one value in units of 10^-27, into the register given, which is read and returned. */
    internal static IntProvider BuildDigitCount(IntProvider[] sum, Register digitCount, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(sum, nameof(sum));
        ArgumentNullException.ThrowIfNull(digitCount, nameof(digitCount));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        steps.Add(Assign(digitCount, If(IsAtLeast(sum[0], 1),
            ByDigits(sum[0], Digits => TWO_INTS_OF_DIGITS + Digits), If(IsAtLeast(sum[1], 1),
            ByDigits(sum[1], Digits => MANTISSA_DIGIT_COUNT + Digits), ByDigits(sum[2], Digits => Digits)))));
        return Score(digitCount);
    }

    /* The steps which round such a sum to nine digits, half up, and the rounded magnitude and its exponent,
     * which the sum's digit count gives. The sum is at least 3.6 * 10^-10, so its first digit is in one of the
     * first two ints. The registers are s.p and s.mr. */
    internal static (IntProvider Rounded, IntProvider Exponent) BuildRounding(IntProvider[] sum,
        List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(sum, nameof(sum));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        Register DigitCount = new("s.p");
        Register RoundedMagnitude = new("s.mr");
        IntProvider First = sum[0];
        IntProvider Second = sum[1];
        IntProvider Third = sum[2];
        IntProvider Digits = BuildDigitCount(sum, DigitCount, steps);

        /* Nine digits from the int the first is in and the one after it, rounded by the tenth. */
        IntProvider FirstPlaces = Sub(Digits, TWO_INTS_OF_DIGITS);
        IntProvider SecondPlaces = Sub(Digits, MANTISSA_DIGIT_COUNT);
        IntProvider FromFirst = If(IsAbove(FirstPlaces, MANTISSA_DIGIT_COUNT),
            Add(Div(First, 10), OneIf(IsAtLeast(Mod(First, 10), HALF_DIGIT))),
            Add(Mul(First, Pow(10, Sub(MANTISSA_DIGIT_COUNT, FirstPlaces))), Div(Second, Pow(10, FirstPlaces)),
                OneIf(IsAtLeast(Mod(Second, Pow(10, FirstPlaces)),
                    Mul(HALF_DIGIT, Pow(10, Sub(FirstPlaces, 1)))))));
        IntProvider FromSecond = Add(Mul(Second, Pow(10, Sub(MANTISSA_DIGIT_COUNT, SecondPlaces))),
            Div(Third, Pow(10, SecondPlaces)),
            OneIf(IsAtLeast(Mod(Third, Pow(10, SecondPlaces)),
                Mul(HALF_DIGIT, Pow(10, Sub(SecondPlaces, 1))))));
        steps.Add(Assign(RoundedMagnitude, If(IsAbove(Digits, TWO_INTS_OF_DIGITS), FromFirst,
            If(IsAbove(Digits, MANTISSA_DIGIT_COUNT), FromSecond, Mul(Third, Pow(10,
                Sub(MANTISSA_DIGIT_COUNT, Max(Digits, 1))))))));
        return (Score(RoundedMagnitude), Sub(Digits, FIXED_POINT_EXPONENT_OFFSET));
    }

    /* Such a sum of the digit count given, D, as its first nine digits m and what is left of it in units of the
     * last of them, f, from 0 up to 1, so that it is (m + f) 10^(D - 9) in units of 10^-27. */
    internal static (IntProvider Mantissa, FloatProvider Fraction) GetLeadingDigits(IntProvider[] sum,
        IntProvider digits)
    {
        ArgumentNullException.ThrowIfNull(sum, nameof(sum));
        ArgumentNullException.ThrowIfNull(digits, nameof(digits));
        IntProvider First = sum[0];
        IntProvider Second = sum[1];
        IntProvider Third = sum[2];
        IntProvider FirstPlaces = Sub(digits, TWO_INTS_OF_DIGITS);
        IntProvider SecondPlaces = Sub(digits, MANTISSA_DIGIT_COUNT);
        ProviderPredicate IsInFirst = IsAbove(digits, TWO_INTS_OF_DIGITS);
        ProviderPredicate IsInSecond = IsAbove(digits, MANTISSA_DIGIT_COUNT);
        IntProvider Mantissa = If(IsInFirst,
            Add(Mul(First, Pow(10, Sub(MANTISSA_DIGIT_COUNT, FirstPlaces))), Div(Second, Pow(10, FirstPlaces))),
            If(IsInSecond, Add(Mul(Second, Pow(10, Sub(MANTISSA_DIGIT_COUNT, SecondPlaces))),
                Div(Third, Pow(10, SecondPlaces))),
                Mul(Third, Pow(10, Sub(MANTISSA_DIGIT_COUNT, Max(digits, 1))))));
        FloatProvider Fraction = FloatIf(IsInFirst,
            FloatDiv(FloatAdd(FromInt(Mod(Second, Pow(10, FirstPlaces))), FloatMul(FromInt(Third), PER_UNIT)),
                FromInt(Pow(10, FirstPlaces))),
            FloatIf(IsInSecond, FloatDiv(FromInt(Mod(Third, Pow(10, SecondPlaces))),
                FromInt(Pow(10, SecondPlaces))), 0f));
        return (Mantissa, Fraction);
    }


    // Private static methods.
    /* The steps which reduce the angle's magnitude x = m 10^(e - 8), held as a whole part and two ints of nine
     * digits after the point, by its k quarter turns, and k, the reduced angle's magnitude as three ints of
     * nine digits after the point, and whether it is negative. r = x - k pi/2 is summed from the lowest int up,
     * its highest holding its whole part too, which is 0 or -1. */
    private static (IntProvider Turns, IntProvider[] Magnitude, ProviderPredicate IsNegative) BuildReduction(
        DecimalOperand value, List<ProgramStep> steps)
    {
        Register MantissaMagnitude = new("s.m");
        Register Turns = new("s.k");
        Register ThirdRest = new("s.r3");
        Register SecondRest = new("s.r2");
        Register FirstRest = new("s.r1");
        IntProvider Places = Sub(MANTISSA_EXPONENT,
            Min(Max(value.Exponent, LOWEST_EXPONENT), HIGHEST_EXPONENT));

        /* |m| is kept, since the product k comes from reads each of its limbs three times. */
        steps.Add(Assign(MantissaMagnitude, Min(Max(Abs(value.Mantissa), MIN_MANTISSA), MAX_MANTISSA)));
        IntProvider Mantissa = Score(MantissaMagnitude);

        /* x = m 10^-p for p from 0 to 13. */
        ProviderPredicate IsOneIntOfFraction = IsAtMost(Places, MANTISSA_DIGIT_COUNT);
        IntProvider Whole = Div(Mantissa, Pow(10, Min(Places, MANTISSA_DIGIT_COUNT)));
        IntProvider FractionHigh = If(IsOneIntOfFraction,
            Mul(Mod(Mantissa, Pow(10, Places)), Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places))),
            Div(Mantissa, Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT))));
        IntProvider FractionLow = If(IsOneIntOfFraction, 0, Mul(Mod(Mantissa,
            Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT))), Pow(10, Sub(TWO_INTS_OF_DIGITS, Places))));

        /* k = round(m 2/pi 10^-p) from Q = A 10^9 + L, m 2/pi 10^9: A + (L + 5 * 10^8) div 10^9 at p = 0, and
         * (A + 5 * 10^(p - 1) + L div 10^9) div 10^p up to p = 9, the rest of L moving nothing, L being left
         * out from p = 4 on; and 0 past p = 9. */
        LimbProduct ByFirst = Product(Mantissa, TWO_OVER_PI_FIRST);
        IntProvider Low = Add(ByFirst.Low, Mul(Div(Mantissa, TWO_OVER_PI_SECOND_SCALE), TWO_OVER_PI_SECOND));
        IntProvider RoundingHalf = Mul(HALF_DIGIT, Pow(10, Sub(Places, 1)));
        steps.Add(Assign(Turns, If(IsEqual(Places, 0),
            Add(ByFirst.High, Div(Add(Low, MANTISSA_LIMIT / 2), MANTISSA_LIMIT)),
            If(IsAtMost(Places, LAST_EXACT_TURN_PLACES), Div(Add(ByFirst.High, RoundingHalf,
                Div(Low, MANTISSA_LIMIT)), Pow(10, Places)), If(IsOneIntOfFraction,
                Div(Add(ByFirst.High, RoundingHalf), Pow(10, Places)), 0)))));
        IntProvider K = Score(Turns);

        /* k pi/2 = k + k h1 10^-9 + k h2 10^-18 + k h3 10^-27 + k h4 10^-27, each product's two parts going to
         * the ints they fall in. */
        LimbProduct ByHalfPiFirst = ProductOfTurns(K, HALF_PI_FIRST);
        LimbProduct ByHalfPiSecond = ProductOfTurns(K, HALF_PI_SECOND);
        LimbProduct ByHalfPiThird = ProductOfTurns(K, HALF_PI_THIRD);
        steps.Add(Assign(ThirdRest, Negate(Add(ByHalfPiThird.Low,
            FromFloat(FloatFloor(FloatAdd(FloatMul(FromInt(K), HALF_PI_REST), HALF)))))));
        steps.Add(Assign(SecondRest, Add(FractionLow, Negate(ByHalfPiSecond.Low), Negate(ByHalfPiThird.High),
            FloorDiv(Score(ThirdRest), MANTISSA_LIMIT))));
        steps.Add(Assign(FirstRest, Add(Mul(Sub(Sub(Whole, K), ByHalfPiFirst.High), MANTISSA_LIMIT),
            FractionHigh, Negate(ByHalfPiFirst.Low), Negate(ByHalfPiSecond.High),
            FloorDiv(Score(SecondRest), MANTISSA_LIMIT))));

        /* |r|, the three ints turned over where r is negative, borrowing from the int above where the one below
         * is not 0. */
        IntProvider R1 = Score(FirstRest);
        IntProvider R2 = FloorMod(Score(SecondRest), MANTISSA_LIMIT);
        IntProvider R3 = FloorMod(Score(ThirdRest), MANTISSA_LIMIT);
        ProviderPredicate IsNegative = IsBelow(R1, 0);
        IntProvider ThirdBorrow = OneIf(IsAbove(R3, 0));
        IntProvider SecondBorrow = OneIf(IsAbove(Add(R2, ThirdBorrow), 0));
        IntProvider[] Magnitude = new IntProvider[]
        {
            If(IsNegative, Sub(Negate(R1), SecondBorrow), R1),
            If(IsNegative, FloorMod(Negate(Add(R2, ThirdBorrow)), MANTISSA_LIMIT), R2),
            If(IsNegative, FloorMod(Negate(R3), MANTISSA_LIMIT), R3)
        };
        return (K, Magnitude, IsNegative);
    }

    /* k times one of pi/2's ints, as Product gives it: from ProductBySmall's two partial products for few
     * quarter turns, and from Product's nine for more. */
    private static LimbProduct ProductOfTurns(IntProvider turns, int halfPiPart)
    {
        ProviderPredicate IsFew = IsBelow(turns, FEW_TURNS);
        LimbProduct Few = ProductBySmall(halfPiPart, turns);
        LimbProduct Many = Product(turns, halfPiPart);
        return new(If(IsFew, Few.High, Many.High), If(IsFew, Few.Low, Many.Low),
            If(IsFew, Few.Guard, Many.Guard));
    }

    /* The steps which split |r| into j whole steps of the tables, assigned to their index, and h, at most half
     * a step in size; and j, and h and h1^2/2 as BuildRemainder gives them. */
    private static (IntProvider TableSteps, IntProvider[] Remainder, IntProvider HalfSquare) BuildTableSteps(
        TrigonometricTables tables, IntProvider[] magnitude, List<ProgramStep> steps)
    {
        steps.Add(Assign(tables.Sines.Index, Div(Add(magnitude[0], tables.Step / 2), tables.Step)));
        IntProvider TableSteps = Score(tables.Sines.Index);
        (IntProvider[] Remainder, IntProvider HalfSquare) = BuildRemainder(
            Sub(magnitude[0], Mul(TableSteps, tables.Step)), magnitude[1], magnitude[2], false, steps);
        return (TableSteps, Remainder, HalfSquare);
    }
}
