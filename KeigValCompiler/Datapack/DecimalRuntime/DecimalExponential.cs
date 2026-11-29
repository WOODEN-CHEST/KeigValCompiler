using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Ten and e raised to a power, as programs, each within one unit in the last place, and exact where the exact
 * result has nine digits, which is ten to a whole power and e to 0. Both split the power's magnitude, times
 * log10(e) for e, into a whole part w and a fraction f, held as two ints of nine digits in units of 10^-9 and
 * 10^-18, and raise ten to it:
 *     10^(w + f)  = 10^w * 10^f              for a power of 0 or more,
 *     10^-(w + f) = 10^(-w - 1) * 10^(1 - f)  for a negative one,
 * so that the exponent is read off the whole part and the mantissa is ten to a fraction g from 0 to 1. Taking
 * g as j/64 + r, with r from 0 to 1/64, 10^g * 10^8 is T e^y for T = 10^(j/64) * 10^8 and y = r ln 10:
 *     T  +  T y  +  T y (y/2 + y^2/6 + y^3/24 + y^4/120),
 * the next term, left out, being below 0.003 of a unit. T is POWERS_OF_TEN[j] plus its float residual, and
 * T y is POWER_OF_TEN_SLOPES[j] times r, worked out exactly from limbs. Only the terms after it, at most about
 * 6.4e5 units of the mantissa, are worked out in float, which leaves them a fraction of a unit off, so that
 * the result is within one unit of the exact value. For 1 - f, with f in the k-th sixty-fourth, j is 63 - k
 * and r is (k + 1)/64 - f, so that the same tables cover both signs; at a whole power r is 1/64, and the
 * mantissa comes to 10^9 exactly, a carry to the next decade. */
internal static class DecimalExponential
{
    // Static fields.
    /* log10(e) = 0.434294481 903251827 651128919, rounded to 27 digits and held as three ints of nine. Its
     * error, below 10^-27, moves the product with a power of ten digits by less than 10^-17. */
    internal const int LOG10_E_HIGH = 434_294_481;
    internal const int LOG10_E_MIDDLE = 903_251_827;
    internal const int LOG10_E_LOW = 651_128_919;

    /* ln(10) * 10^-9 and ln(10) * 10^-18, each the float nearest to it, which turn the two parts of r into
     * y. */
    internal const float LN_10_PER_UNIT = 2.302585E-09f;
    internal const float LN_10_PER_LOW_UNIT = 2.302585E-18f;

    /* Below this exponent a power's magnitude is under 10^-10, and ten or e raised to it rounds to 1. */
    private const int LOWEST_EXPONENT = -10;

    /* The fraction's units, and a sixty-fourth in its upper one. */
    private const int FRACTION_UNIT = MANTISSA_LIMIT;
    private const int FRACTION_STEP = FRACTION_UNIT / DecimalTables.POWER_OF_TEN_STEPS;
    private const int LAST_STEP = DecimalTables.POWER_OF_TEN_STEPS - 1;
    private const int MOST_PLACES = 2 * MANTISSA_DIGIT_COUNT;

    /* The product of a slope and r1 is SLOPE_DIVISOR * T * r1 / 10^9 of the mantissa, so its low nine digits
     * hold whole units of this size. */
    private const int SLOPE_LOW_UNIT = FRACTION_UNIT / DecimalTables.SLOPE_DIVISOR;
    private const float SLOPE_LOW_SCALE = DecimalTables.SLOPE_DIVISOR * 1e-9f;
    private const float SLOPE_REST_SCALE = DecimalTables.SLOPE_DIVISOR * 1e-18f;

    /* The series' coefficients after its first two terms. */
    private const float HALF = 0.5f;
    private const float SIXTH = 1f / 6f;
    private const float TWENTY_FOURTH = 1f / 24f;
    private const float HUNDRED_TWENTIETH = 1f / 120f;

    /* At an exponent of nine e's product moves up a place, each int of nine digits giving its top digit, a
     * whole number of TENTH_OF_UNIT, to the one above, and the whole part fits an int while the upper int
     * stays below TENS_LIMIT. */
    private const int TENTH_OF_UNIT = MANTISSA_LIMIT / 10;
    private const int TENS_LIMIT = MIN_MANTISSA;


    // Internal static methods.
    /* 10^power: 10 commands. A power of ten digits or more saturates to an infinity or to zero, and one below
     * 10^-10 gives 1. */
    internal static ProviderProgram Exp10Program(DecimalOperand power, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(power, nameof(power));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        IntProvider Magnitude = GetGuardedMagnitude(power);
        /* How many of the magnitude's digits come after the point, from none for a whole number of nine digits
         * up to eighteen, the first nine going to the fraction's upper int and the rest to its lower one. */
        IntProvider Places = Sub(MANTISSA_EXPONENT,
            Min(Max(power.Exponent, LOWEST_EXPONENT), MANTISSA_EXPONENT));
        ProviderPredicate IsOneIntOfFraction = IsAtMost(Places, MANTISSA_DIGIT_COUNT);
        /* Nine places or more leave no whole part, which dividing by 10^9 gives as well. */
        IntProvider Whole = Div(Magnitude, Pow(10, Min(Places, MANTISSA_DIGIT_COUNT)));
        IntProvider FractionHigh = If(IsOneIntOfFraction,
            Mul(Mod(Magnitude, Pow(10, Places)), Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places))),
            Div(Magnitude, Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT))));
        IntProvider FractionLow = If(IsOneIntOfFraction, 0,
            Mul(Mod(Magnitude, Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT))), Pow(10, Sub(MOST_PLACES, Places))));

        ProviderPredicate IsOutOfRange = IsAtLeast(power.Exponent, MANTISSA_DIGIT_COUNT);
        return BuildPowerOfTen("exp10", Array.Empty<ProgramStep>(), IsNegative(power), Whole, FractionHigh,
            FractionLow, new[]
            {
                ReturnNaN(IsNaN(power)),
                ReturnInfinity(AllOf(IsOutOfRange, IsAbove(power.Mantissa, 0)), 1),
                ReturnZero(IsOutOfRange),
                ReturnOne(AnyOf(IsZero(power), IsBelow(power.Exponent, LOWEST_EXPONENT)))
            }, 1, result);
    }

    /* e^power, as 10^(power * log10(e)): 14 commands. The product's digits are worked out exactly from log10(e)
     * to 27 digits, eighteen of them past the point, so that the fraction of a power of ten digits keeps all
     * of its digits. A power past about 2.3 * 10^9 either way saturates to an infinity or to zero. */
    internal static ProviderProgram ExpProgram(DecimalOperand power, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(power, nameof(power));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register PowerMagnitude = new("t.a");
        Register LowDigits = new("t.p1");
        Register MiddleDigits = new("t.p2");
        Register WholeDigits = new("t.p3");

        /* The magnitude times log10(e), in units of the magnitude's last digit: a whole part, and two ints of
         * nine digits after the point, each of the two lower ones still holding the carry into the one above.
         * The magnitude is kept first, since the five parts of products read each of its limbs three times. */
        IntProvider Magnitude = Score(PowerMagnitude);
        LimbProduct ByHigh = Product(Magnitude, LOG10_E_HIGH);
        LimbProduct ByMiddle = Product(Magnitude, LOG10_E_MIDDLE);
        LimbProduct ByLow = Product(Magnitude, LOG10_E_LOW);
        List<ProgramStep> Steps = new()
        {
            Assign(PowerMagnitude, GetGuardedMagnitude(power)),
            Assign(LowDigits, Add(ByMiddle.Low, ByLow.High)),
            Assign(MiddleDigits, Add(ByHigh.Low, ByMiddle.High, Div(Score(LowDigits), FRACTION_UNIT))),
            Assign(WholeDigits, Add(ByHigh.High, Div(Score(MiddleDigits), FRACTION_UNIT)))
        };
        IntProvider Upper = Score(WholeDigits);
        IntProvider Middle = Mod(Score(MiddleDigits), FRACTION_UNIT);
        IntProvider Lower = Mod(Score(LowDigits), FRACTION_UNIT);

        /* Moved by the magnitude's exponent: one place up at an exponent of nine, or down by as many places as
         * the magnitude has after the point. */
        IntProvider Exponent = Min(Max(power.Exponent, LOWEST_EXPONENT), MANTISSA_DIGIT_COUNT);
        IntProvider Places = Sub(MANTISSA_EXPONENT, Exponent);
        ProviderPredicate IsTens = IsBelow(Places, 0);
        ProviderPredicate IsOneIntOfFraction = IsAtMost(Places, MANTISSA_DIGIT_COUNT);
        IntProvider Shift = Pow(10, Places);
        IntProvider RestShift = Pow(10, Sub(MANTISSA_DIGIT_COUNT, Places));
        IntProvider FarShift = Pow(10, Sub(Places, MANTISSA_DIGIT_COUNT));
        IntProvider FarRestShift = Pow(10, Sub(MOST_PLACES, Places));
        /* At an exponent of nine the whole part is ten times the upper int, which is kept below 10^8 so that it
         * fits; at or past it the result saturates. */
        IntProvider Whole = If(IsTens, Add(Mul(Min(Upper, TENS_LIMIT - 1), 10), Div(Middle, TENTH_OF_UNIT)),
            If(IsOneIntOfFraction, Div(Upper, Shift), 0));
        IntProvider FractionHigh = If(IsTens,
            Add(Mul(Mod(Middle, TENTH_OF_UNIT), 10), Div(Lower, TENTH_OF_UNIT)),
            If(IsOneIntOfFraction, Add(Mul(Mod(Upper, Shift), RestShift), Div(Middle, Shift)),
                Div(Upper, FarShift)));
        IntProvider FractionLow = If(IsTens, Mul(Mod(Lower, TENTH_OF_UNIT), 10),
            If(IsOneIntOfFraction, Add(Mul(Mod(Middle, Shift), RestShift), Div(Lower, Shift)),
                Add(Mul(Mod(Upper, FarShift), FarRestShift), Div(Middle, FarShift))));

        ProviderPredicate IsOutOfRange = AnyOf(IsAbove(power.Exponent, MANTISSA_DIGIT_COUNT),
            AllOf(IsEqual(power.Exponent, MANTISSA_DIGIT_COUNT), IsAtLeast(Upper, TENS_LIMIT)));
        return BuildPowerOfTen("exp", Steps, IsNegative(power), Whole, FractionHigh, FractionLow, new[]
        {
            ReturnNaN(IsNaN(power)),
            ReturnInfinity(AllOf(IsOutOfRange, IsAbove(power.Mantissa, 0)), 1),
            ReturnZero(IsOutOfRange),
            ReturnOne(AnyOf(IsZero(power), IsBelow(power.Exponent, LOWEST_EXPONENT)))
        }, 1, result);
    }

    /* The steps after the leading ones, which raise ten to the power whose magnitude is whole plus a fraction
     * of fractionHigh * 10^-9 + fractionLow * 10^-18, negative where isNegative holds, and write the result of
     * the sign given, the special results going first. Every provider given has to be safe to evaluate for any
     * operand, and the registers the leading steps assign must not share a name with the ones here, t.r1,
     * t.r2, t.s, t.hi, t.lo, t.mr and t.ex, since in game a name is a score. */
    internal static ProviderProgram BuildPowerOfTen(string name, IEnumerable<ProgramStep> leadingSteps,
        ProviderPredicate isNegative, IntProvider whole, IntProvider fractionHigh, IntProvider fractionLow,
        IReadOnlyList<DecimalSpecialResult> specials, IntProvider sign, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(name, nameof(name));
        ArgumentNullException.ThrowIfNull(leadingSteps, nameof(leadingSteps));
        ArgumentNullException.ThrowIfNull(isNegative, nameof(isNegative));
        ArgumentNullException.ThrowIfNull(whole, nameof(whole));
        ArgumentNullException.ThrowIfNull(fractionHigh, nameof(fractionHigh));
        ArgumentNullException.ThrowIfNull(fractionLow, nameof(fractionLow));
        ArgumentNullException.ThrowIfNull(specials, nameof(specials));
        ArgumentNullException.ThrowIfNull(sign, nameof(sign));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register LowRest = new("t.r2");
        Register HighRest = new("t.r1");
        Register Slope = new("t.s");
        Register SlopeHigh = new("t.hi");
        Register SlopeLow = new("t.lo");
        Register RoundedMagnitude = new("t.mr");
        Register ResultExponent = new("t.ex");

        /* r as r1 * 10^-9 + r2 * 10^-18. For a negative power, r is what takes f up to the next step, borrowing
         * from r1 where f has lower digits, which the remainder below leaves 0 where it has none. */
        IntProvider Step = Div(fractionHigh, FRACTION_STEP);
        List<ProgramStep> Steps = new(leadingSteps)
        {
            Assign(LowRest, If(isNegative, Mod(Sub(FRACTION_UNIT, fractionLow), FRACTION_UNIT), fractionLow))
        };
        IntProvider R2 = Score(LowRest);
        Steps.Add(Assign(DecimalTables.INDEX, If(isNegative, Sub(LAST_STEP, Step), Step)));
        Steps.Add(Assign(HighRest, If(isNegative,
            Sub(Sub(FRACTION_STEP, Mod(fractionHigh, FRACTION_STEP)), OneIf(IsAbove(R2, 0))),
            Mod(fractionHigh, FRACTION_STEP))));
        IntProvider R1 = Score(HighRest);

        /* The slope is read once, since the product reads each of its limbs three times. */
        Steps.Add(Assign(Slope, Lookup(DecimalTables.POWER_OF_TEN_SLOPES)));
        LimbProduct SlopeProduct = Product(Score(Slope), R1);
        Steps.Add(Assign(SlopeHigh, SlopeProduct.High));
        Steps.Add(Assign(SlopeLow, SlopeProduct.Low));
        IntProvider High = Score(SlopeHigh);
        IntProvider Low = Score(SlopeLow);

        /* T y, its whole units and the rest, which holds what r2 adds. */
        IntProvider LinearWhole = Add(Mul(High, DecimalTables.SLOPE_DIVISOR), Div(Low, SLOPE_LOW_UNIT));
        FloatProvider LinearRest = FloatAdd(FloatMul(FromInt(Mod(Low, SLOPE_LOW_UNIT)), SLOPE_LOW_SCALE),
            FloatMul(FromInt(Score(Slope)), FromInt(R2), SLOPE_REST_SCALE));
        FloatProvider Y = FloatAdd(FloatMul(FromInt(R1), LN_10_PER_UNIT),
            FloatMul(FromInt(R2), LN_10_PER_LOW_UNIT));
        FloatProvider Series = FloatAdd(HALF, FloatMul(Y, FloatAdd(SIXTH,
            FloatMul(Y, FloatAdd(TWENTY_FOURTH, FloatMul(Y, HUNDRED_TWENTIETH))))));
        FloatProvider Higher = FloatMul(FloatAdd(FromInt(LinearWhole), LinearRest), Y, Series);
        /* Rounded half up, which with every term but the residual positive keeps the float at 0 or more. */
        FloatProvider Rest = FloatAdd(FloatLookup(DecimalTables.POWER_OF_TEN_RESIDUALS), LinearRest, HALF,
            Higher);
        Steps.Add(Assign(RoundedMagnitude, Add(Lookup(DecimalTables.POWERS_OF_TEN), LinearWhole,
            FromFloat(FloatFloor(Rest)))));

        /* The exponent is kept, since the two commands which write the result read it five times. */
        Steps.Add(Assign(ResultExponent, If(isNegative, Sub(-1, whole), whole)));
        Steps.AddRange(Assemble(specials, sign, Score(RoundedMagnitude), Score(ResultExponent), result));
        return new(name, Steps);
    }


    // Private static methods.
    /* The power's magnitude, kept to nine digits so that a special value cannot make the arithmetic fail. */
    private static IntProvider GetGuardedMagnitude(DecimalOperand power) =>
        Abs(Min(Max(power.Mantissa, -MAX_MANTISSA), MAX_MANTISSA));
}
