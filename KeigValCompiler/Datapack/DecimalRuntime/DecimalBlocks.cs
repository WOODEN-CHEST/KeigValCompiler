using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Semantician;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* What the decimal programs are built from. The programs are the specification of the decimal arithmetic a
 * datapack runs, the same one TwoIntDecimal gives the compiler, and every one of them follows four rules:
 *   1. It is built of the number provider model's nodes alone, in programs of assignments and loops. The C#
 *      only builds trees, and never computes with a value the program will see.
 *   2. No command fails and no predicate swallows an error, on any operand, special values included, since a
 *      failing command stores 0 in game. Exponents are clamped and divisors guarded wherever a special value
 *      would otherwise make an intermediate overflow.
 *   3. Floats only estimate, and exact integer arithmetic decides: no result of an exact or correctly
 *      rounded operation depends on how a float rounds. A function which approximates may also work out in
 *      float the terms far below its last digit, within the error measured for it.
 *   4. Rounding is half away from zero, and there is no negative zero.
 * A program's result registers must not be its operands' registers: the two commands which write a result both
 * read the operands. */
internal static class DecimalBlocks
{
    // Static fields.
    internal const int MAX_MANTISSA = TwoIntDecimal.MAX_MANTISSA;
    internal const int MIN_MANTISSA = TwoIntDecimal.MIN_MANTISSA;
    internal const int MANTISSA_LIMIT = TwoIntDecimal.MANTISSA_LIMIT;
    internal const int MANTISSA_DIGIT_COUNT = TwoIntDecimal.MANTISSA_DIGIT_COUNT;
    internal const int MANTISSA_EXPONENT = TwoIntDecimal.MANTISSA_EXPONENT;
    internal const int MAX_EXPONENT = TwoIntDecimal.MAX_EXPONENT;
    internal const int MIN_EXPONENT = TwoIntDecimal.MIN_EXPONENT;
    internal const int INFINITY_EXPONENT = TwoIntDecimal.INFINITY_EXPONENT;

    /* Exponents are clamped to this on either side before they are added or subtracted, so that two of them and
     * a little more stay inside int, the infinities' exponent among them. It lies just past the usable range,
     * so a clamped exponent still places a finite value exactly. */
    internal const int EXPONENT_CLAMP = 1_000_000_000;

    /* A float estimate of a quotient is lowered by this much, which keeps it at the true quotient or one below,
     * never above, for quotients up to 10^6, whose estimates are off by far less. */
    internal const float ESTIMATE_BIAS = 0.3f;

    /* Three decimal digits, the size of a limb. */
    internal const int LIMB = 1_000;
    internal const int TWO_LIMBS = 1_000_000;

    private const int HIGHEST_POWER_OF_TEN = 9;

    /* Where ProductBySmall splits its large operand. */
    private const int SMALL_PRODUCT_SPLIT = 100_000;

    /* BuildQuotient corrects a quotient in thousandths of its last digit, and rounds it half up. */
    private const int CORRECTION_SCALE = 1000;
    private const float CORRECTION_UNITS = 1000f;
    private const float HALF = 0.5f;
    private const int HALF_DIGIT = 5;


    // Internal static methods.
    /* Special values. */
    internal static ProviderPredicate IsNaN(DecimalOperand value) =>
        Not(IsBetween(value.Mantissa, -MAX_MANTISSA, MAX_MANTISSA));

    internal static ProviderPredicate IsInfinity(DecimalOperand value) =>
        AllOf(IsBetween(value.Mantissa, -MAX_MANTISSA, MAX_MANTISSA),
            IsEqual(value.Exponent, INFINITY_EXPONENT));

    internal static ProviderPredicate IsZero(DecimalOperand value) => IsEqual(value.Mantissa, 0);

    internal static ProviderPredicate IsNegative(DecimalOperand value) => IsBelow(value.Mantissa, 0);

    /* Whether both are negative or neither is, zero counting as not negative, which is how TwoIntDecimal
     * decides the sign of a product or a quotient, and whether a sum adds magnitudes. */
    internal static ProviderPredicate HaveSameSign(DecimalOperand left, DecimalOperand right) =>
        AnyOf(AllOf(IsAtLeast(left.Mantissa, 0), IsAtLeast(right.Mantissa, 0)),
            AllOf(IsBelow(left.Mantissa, 0), IsBelow(right.Mantissa, 0)));

    /* The value of the opposite sign, for an operand known not to be NaN, whose mantissa may have no
     * opposite. */
    internal static DecimalOperand Negated(DecimalOperand value) => new(Negate(value.Mantissa), value.Exponent);

    internal static IntProvider ClampExponent(IntProvider exponent) =>
        Min(Max(exponent, -EXPONENT_CLAMP), EXPONENT_CLAMP);

    internal static int PowerOfTen(int exponent)
    {
        if ((exponent < 0) || (exponent > HIGHEST_POWER_OF_TEN))
        {
            throw new ArgumentOutOfRangeException(nameof(exponent), $"10^{exponent} is not an int.");
        }
        int Power = 1;
        for (int Step = 0; Step < exponent; Step++)
        {
            Power *= 10;
        }
        return Power;
    }

    /* Trees of comparisons. */
    /* A balanced tree choosing between the cases from first to last, where isAtLeast(k) tells whether the case
     * is k or later. Conditionals are lazy, so it costs one comparison a level. */
    internal static IntProvider ByCases(int first, int last, Func<int, ProviderPredicate> isAtLeast,
        Func<int, IntProvider> leaf)
    {
        ArgumentNullException.ThrowIfNull(isAtLeast, nameof(isAtLeast));
        ArgumentNullException.ThrowIfNull(leaf, nameof(leaf));
        if (first == last)
        {
            return leaf(first);
        }
        int Middle = first + ((last - first + 1) / 2);
        return If(isAtLeast(Middle), ByCases(Middle, last, isAtLeast, leaf),
            ByCases(first, Middle - 1, isAtLeast, leaf));
    }

    /* By the number of decimal digits of a value from 0 to int.MaxValue, 0 having one: four comparisons. */
    internal static IntProvider ByDigits(IntProvider value, Func<int, IntProvider> leaf) =>
        ByCases(1, MANTISSA_DIGIT_COUNT + 1, Digits => IsAtLeast(value, PowerOfTen(Digits - 1)), leaf);

    /* The value scaled to nine digits by a power of ten, which the leaf of ByDigits for its digit count gives;
     * a value of ten digits is left as it is. */
    internal static IntProvider ScaleToNineDigits(IntProvider value, int digitCount)
    {
        return (digitCount <= MANTISSA_DIGIT_COUNT) ? Mul(value, PowerOfTen(MANTISSA_DIGIT_COUNT - digitCount))
            : value;
    }

    /* Arithmetic. */
    /* The exact product of two magnitudes below 2^30, from three digit limbs, every partial product and column
     * sum of which stays below 2^31. A constant's limbs are written as constants. */
    internal static LimbProduct Product(IntProvider left, IntProvider right)
    {
        IntProvider Left0 = GetLimb(left, 0);
        IntProvider Left1 = GetLimb(left, 1);
        IntProvider Left2 = GetLimb(left, 2);
        IntProvider Right0 = GetLimb(right, 0);
        IntProvider Right1 = GetLimb(right, 1);
        IntProvider Right2 = GetLimb(right, 2);

        return FromColumns(Mul(Left0, Right0), Add(Mul(Left0, Right1), Mul(Left1, Right0)),
            Add(Mul(Left0, Right2), Mul(Left1, Right1), Mul(Left2, Right0)),
            Add(Mul(Left1, Right2), Mul(Left2, Right1)), Mul(Left2, Right2));
    }

    /* The exact square of a magnitude below 2^30, as Product gives it, from six partial products where Product
     * takes nine, each cross product of two limbs counted twice. */
    internal static LimbProduct Square(IntProvider value)
    {
        IntProvider Limb0 = GetLimb(value, 0);
        IntProvider Limb1 = GetLimb(value, 1);
        IntProvider Limb2 = GetLimb(value, 2);
        return FromColumns(Mul(Limb0, Limb0), Mul(2, Limb0, Limb1), Add(Mul(2, Limb0, Limb2), Mul(Limb1, Limb1)),
            Mul(2, Limb1, Limb2), Mul(Limb2, Limb2));
    }

    /* The exact product of a magnitude below 10^9 and one below 10^5 / 10, the first split at 10^5: as
     * Product's, its high nine digits and its low nine, from two products, each of which reads the small
     * magnitude once, where Product reads each of its limbs several times. Both partial products and the low
     * sum, below 2.1 * 10^9, stay inside int. A constant's two parts are written as constants. */
    internal static LimbProduct ProductBySmall(IntProvider large, IntProvider small)
    {
        IntProvider LargeHigh = Div(large, SMALL_PRODUCT_SPLIT);
        IntProvider LargeLow = Mod(large, SMALL_PRODUCT_SPLIT);
        if (large is IntConstant Known)
        {
            LargeHigh = Known.Value / SMALL_PRODUCT_SPLIT;
            LargeLow = Known.Value % SMALL_PRODUCT_SPLIT;
        }
        IntProvider Upper = Mul(LargeHigh, small);
        IntProvider LowSum = Add(Mul(Mod(Upper, MANTISSA_LIMIT / SMALL_PRODUCT_SPLIT), SMALL_PRODUCT_SPLIT),
            Mul(LargeLow, small));
        return new(Add(Div(Upper, MANTISSA_LIMIT / SMALL_PRODUCT_SPLIT), Div(LowSum, MANTISSA_LIMIT)),
            Mod(LowSum, MANTISSA_LIMIT), Mod(Div(LowSum, TWO_LIMBS), LIMB));
    }

    /* floor(value * scale / divisor) or one less, from one float division lowered by ESTIMATE_BIAS, for a
     * divisor of nine digits and a quotient below 10^6. */
    internal static IntProvider EstimateQuotient(IntProvider value, float scale, IntProvider divisor) =>
        Max(FromFloat(FloatSub(FloatDiv(FloatMul(FromInt(value), scale), FromInt(divisor)), ESTIMATE_BIAS)), 0);

    /* value * 10^k - quotient * divisor, exactly, for k from 1 to 6, a value below a divisor of nine digits,
     * and the quotient floor(value * 10^k / divisor) or one less, so that the result is in [0, 2 * divisor).
     * Neither value * 10^k nor quotient * divisor fits an int, so the divisor D is split:
     *   k <= 2:  (value - q * (D div 10^k)) * 10^k - q * (D mod 10^k)
     *   k >= 3:  with qh and ql the quotient's digits above and below its last three, the remainder of qh,
     *            which HighRemainder gives, carried on through ql by FinishRemainder. */
    internal static IntProvider ExactRemainder(IntProvider value, IntProvider quotient, IntProvider divisor,
        int k)
    {
        if ((k < 1) || (k > 6))
        {
            throw new ArgumentOutOfRangeException(nameof(k),
                "A remainder is taken one to six digits at a time.");
        }
        if (k <= 2)
        {
            return Add(Mul(Sub(value, Mul(quotient, Div(divisor, PowerOfTen(k)))), PowerOfTen(k)),
                Negate(Mul(quotient, Mod(divisor, PowerOfTen(k)))));
        }
        return FinishRemainder(HighRemainder(value, Div(quotient, LIMB), divisor, k), Mod(quotient, LIMB),
            divisor);
    }

    /* value * 10^(k-3) - quotientHigh * divisor, for k from 3 to 6: what is left once the quotient's digits
     * above its last three are taken,
     *   (value - qh * (D div 10^(k-3))) * 10^(k-3) - qh * (D mod 10^(k-3)). */
    internal static IntProvider HighRemainder(IntProvider value, IntProvider quotientHigh, IntProvider divisor,
        int k)
    {
        if ((k < 3) || (k > 6))
        {
            throw new ArgumentOutOfRangeException(nameof(k), "The high part covers three to six digits.");
        }
        if (k == 3)
        {
            return Sub(value, Mul(quotientHigh, divisor));
        }
        return Sub(Mul(Sub(value, Mul(quotientHigh, Div(divisor, PowerOfTen(k - 3)))), PowerOfTen(k - 3)),
            Mul(quotientHigh, Mod(divisor, PowerOfTen(k - 3))));
    }

    /* partial * 1000 - quotientLow * divisor, which takes three more digits of quotient,
     *   (partial - ql * (D div 1000)) * 1000 - ql * (D mod 1000). */
    internal static IntProvider FinishRemainder(IntProvider partial, IntProvider quotientLow,
        IntProvider divisor) => Add(Mul(Sub(partial, Mul(quotientLow, Div(divisor, LIMB))), LIMB),
            Negate(Mul(quotientLow, Mod(divisor, LIMB))));

    /* numerator * 10^p / divisor for a numerator of up to nine digits and a divisor of nine, p being 8 if the
     * numerator is the larger and 9 if not, so that the quotient has nine digits: four commands, in two chunks of
     * long division, five or six quotient digits and then three, each from one float estimate and an exact
     * remainder which corrects it. A divisor of fewer digits does as well, with p = 9 for a numerator below it,
     * and so does one up to 1.07 * 10^9, past which twice it and a little more no longer fit an int. The four
     * registers are named after the prefix given. */
    internal static LongDivision DivideNineDigits(IntProvider numerator, IntProvider divisor,
        string prefix = "t")
    {
        ArgumentNullException.ThrowIfNull(numerator, nameof(numerator));
        ArgumentNullException.ThrowIfNull(divisor, nameof(divisor));
        ArgumentNullException.ThrowIfNull(prefix, nameof(prefix));
        Register FirstQuotient = new(prefix + ".q1");
        Register FirstRemainder = new(prefix + ".r1");
        Register SecondQuotient = new(prefix + ".q2");
        Register SecondRemainder = new(prefix + ".r2");
        ProviderPredicate IsNumeratorLarger = IsAtLeast(numerator, divisor);

        IntProvider Q1 = Score(FirstQuotient);
        IntProvider R1 = Score(FirstRemainder);
        IntProvider Q2 = Score(SecondQuotient);
        IntProvider R2 = Score(SecondRemainder);
        /* N * 10^k - q1 * D, for k = 5 when the quotient starts at 1 or more and 6 when it starts below. */
        IntProvider FirstPartial = If(IsNumeratorLarger, HighRemainder(numerator, Div(Q1, LIMB), divisor, 5),
            HighRemainder(numerator, Div(Q1, LIMB), divisor, 6));
        ProviderPredicate IsRemainderOver = IsAtLeast(R2, divisor);
        ProgramStep[] Steps =
        {
            Assign(FirstQuotient, If(IsNumeratorLarger, EstimateQuotient(numerator, 1e5f, divisor),
                EstimateQuotient(numerator, 1e6f, divisor))),
            Assign(FirstRemainder, FinishRemainder(FirstPartial, Mod(Q1, LIMB), divisor)),
            Assign(SecondQuotient, EstimateQuotient(R1, 1000f, divisor)),
            /* R1 may be up to twice the divisor, so the second quotient may have four digits, which the low part
             * of the remainder takes whole. */
            Assign(SecondRemainder, FinishRemainder(R1, Q2, divisor))
        };
        return new(Steps, Q1, Q2, IsRemainderOver, If(IsRemainderOver, Sub(R2, divisor), R2), IsNumeratorLarger);
    }

    /* The steps which divide (Mn + Fn) by (Md + Fd), two values each given as a mantissa of nine digits and its
     * share, Fn / Mn and Fd / Md, below 10^-8, Fn and Fd being what lies below the mantissa's last digit; and the
     * quotient's magnitude, rounded half up, and its exponent, the one given being that of a quotient whose
     * numerator's mantissa is the larger and which stays in its decade. Seven commands, BuildCorrectedQuotient's
     * and BuildRoundedQuotient's, the registers named after the prefix given. */
    internal static (IntProvider Magnitude, IntProvider Exponent) BuildQuotient(IntProvider numerator,
        FloatProvider numeratorShare, IntProvider divisor, FloatProvider divisorShare, IntProvider exponent,
        string prefix, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(numeratorShare, nameof(numeratorShare));
        ArgumentNullException.ThrowIfNull(divisorShare, nameof(divisorShare));
        CorrectedQuotient Quotient = BuildCorrectedQuotient(numerator, numeratorShare, divisor, divisorShare,
            prefix, steps);
        return BuildRoundedQuotient(Quotient, exponent, prefix, steps);
    }

    /* The steps which divide the mantissas by DivideNineDigits and correct what it leaves, R, in float, in
     * thousandths of the quotient Q's last digit, kept in a register:
     *     (Mn + Fn) / (Md + Fd) = (Q + R / Md)(1 + Fn / Mn) / (1 + Fd / Md),
     * the correction staying within about 11 units; and the quotient and its correction. Five commands. */
    internal static CorrectedQuotient BuildCorrectedQuotient(IntProvider numerator, FloatProvider numeratorShare,
        IntProvider divisor, FloatProvider divisorShare, string prefix, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        LongDivision Division = DivideNineDigits(numerator, divisor, prefix);
        steps.AddRange(Division.Steps);
        return BuildCorrection(Division, divisor, numeratorShare, divisorShare, null, null, prefix, steps);
    }

    /* The step which corrects a long division's quotient, as BuildCorrectedQuotient describes, and the quotient
     * and its correction. A share may be null where it is 0; with no numerator's share, 1 / (1 + Fd / Md), within
     * 10^-8 of 1, is left out. Where relativeCorrection r is given, the quotient is taken times 1 + r as well
     * where correctionCondition holds, for an r small enough that the correction stays inside int. */
    internal static CorrectedQuotient BuildCorrection(LongDivision division, IntProvider divisor,
        FloatProvider? numeratorShare, FloatProvider? divisorShare, FloatProvider? relativeCorrection,
        ProviderPredicate? correctionCondition, string prefix, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(division, nameof(division));
        ArgumentNullException.ThrowIfNull(divisor, nameof(divisor));
        ArgumentNullException.ThrowIfNull(prefix, nameof(prefix));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        Register Correction = new(prefix + ".cq");
        IntProvider Quotient = division.Quotient;
        FloatProvider RemainderPart = FloatDiv(FromInt(division.Remainder), FromInt(divisor));
        FloatProvider Past = RemainderPart;
        if (numeratorShare != null)
        {
            Past = FloatAdd(RemainderPart, FloatDiv(FloatMul(FloatAdd(FromInt(Quotient), RemainderPart),
                (divisorShare == null) ? numeratorShare : FloatSub(numeratorShare, divisorShare)),
                FloatAdd(1f, divisorShare ?? 0f)));
        }
        else if (divisorShare != null)
        {
            Past = FloatSub(RemainderPart, FloatMul(FloatAdd(FromInt(Quotient), RemainderPart), divisorShare));
        }
        if (relativeCorrection != null)
        {
            FloatProvider Corrected = FloatAdd(FloatMul(Past, FloatAdd(1f, relativeCorrection)),
                FloatMul(FromInt(Quotient), relativeCorrection));
            Past = (correctionCondition == null) ? Corrected : FloatIf(correctionCondition, Corrected, Past);
        }
        steps.Add(Assign(Correction, FromFloat(FloatFloor(FloatAdd(FloatMul(Past, CORRECTION_UNITS), HALF)))));
        return new(Quotient, Score(Correction), division.IsNumeratorLarger);
    }

    /* The two steps which round a corrected quotient at its last digit, half up, or at the digit before or after
     * it where the correction takes it into the next decade or the one before, and its magnitude and exponent,
     * the one given being that of a quotient whose numerator's mantissa is the larger and which stays in its
     * decade. */
    internal static (IntProvider Magnitude, IntProvider Exponent) BuildRoundedQuotient(CorrectedQuotient quotient,
        IntProvider exponent, string prefix, List<ProgramStep> steps)
    {
        ArgumentNullException.ThrowIfNull(quotient, nameof(quotient));
        ArgumentNullException.ThrowIfNull(exponent, nameof(exponent));
        ArgumentNullException.ThrowIfNull(prefix, nameof(prefix));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        Register RoundedMagnitude = new(prefix + ".mr");
        Register ResultExponent = new(prefix + ".ex");
        IntProvider Quotient = quotient.Quotient;
        IntProvider PastThousandths = quotient.Thousandths;
        IntProvider Floored = Add(Quotient, FloorDiv(PastThousandths, CORRECTION_SCALE));
        ProviderPredicate IsNextDecade = IsAtLeast(Floored, MANTISSA_LIMIT);
        ProviderPredicate IsDecadeBefore = IsBelow(Floored, MIN_MANTISSA);
        steps.Add(Assign(RoundedMagnitude, If(IsNextDecade, Div(Add(Floored, HALF_DIGIT), 10),
            If(IsDecadeBefore, Add(Mul(Quotient, 10), FloorDiv(Add(PastThousandths, CORRECTION_SCALE / 20),
                CORRECTION_SCALE / 10)), Add(Quotient, FloorDiv(Add(PastThousandths, CORRECTION_SCALE / 2),
                CORRECTION_SCALE))))));
        steps.Add(Assign(ResultExponent, Add(exponent, OneIf(IsNextDecade), Negate(OneIf(IsDecadeBefore)),
            Negate(OneIf(Not(quotient.IsNumeratorLarger))))));
        return (Score(RoundedMagnitude), Score(ResultExponent));
    }

    /* A remainder in [0, 2 * divisor), brought below the divisor. */
    internal static IntProvider ReduceOnce(IntProvider remainder, IntProvider divisor) =>
        If(IsAtLeast(remainder, divisor), Sub(remainder, divisor), remainder);

    /* Results. */
    internal static DecimalSpecialResult ReturnValue(ProviderPredicate condition, DecimalOperand value) =>
        new(condition, value.Mantissa, value.Exponent);

    internal static DecimalSpecialResult ReturnNaN(ProviderPredicate condition) =>
        new(condition, MANTISSA_LIMIT, 0);

    internal static DecimalSpecialResult ReturnZero(ProviderPredicate condition) => new(condition, 0, 0);

    internal static DecimalSpecialResult ReturnInfinity(ProviderPredicate condition, IntProvider sign) =>
        new(condition, Mul(sign, MAX_MANTISSA), INFINITY_EXPONENT);

    internal static DecimalSpecialResult ReturnOne(ProviderPredicate condition) =>
        new(condition, MIN_MANTISSA, 0);

    /* The two commands which end an operation and write its result. The general result is a sign, a magnitude
     * which is 0 for a zero result and exactly 10^9 for a rounding carry, and the exponent before that carry;
     * an exponent past the usable range saturates to an infinity or to zero, as FromComponents does. The
     * special results are tried in order before it, the first which holds winning. */
    internal static ProgramStep[] Assemble(IReadOnlyList<DecimalSpecialResult> specials, IntProvider sign,
        IntProvider magnitude, IntProvider exponent, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(specials, nameof(specials));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        ProviderPredicate IsCarry = IsEqual(magnitude, MANTISSA_LIMIT);
        IntProvider FinalExponent = Add(exponent, OneIf(IsCarry));
        IntProvider FinalMagnitude = If(IsCarry, MIN_MANTISSA, magnitude);
        ProviderPredicate IsResultZero = IsEqual(magnitude, 0);
        ProviderPredicate IsOverflow = IsAbove(FinalExponent, MAX_EXPONENT);
        ProviderPredicate IsUnderflow = IsBelow(FinalExponent, MIN_EXPONENT);

        IntProvider Mantissa = If(IsResultZero, 0, If(IsOverflow, Mul(sign, MAX_MANTISSA),
            If(IsUnderflow, 0, Mul(sign, FinalMagnitude))));
        IntProvider Exponent = If(IsResultZero, 0, If(IsOverflow, INFINITY_EXPONENT,
            If(IsUnderflow, 0, FinalExponent)));
        for (int Index = specials.Count - 1; Index >= 0; Index--)
        {
            Mantissa = If(specials[Index].Condition, specials[Index].Mantissa, Mantissa);
            Exponent = If(specials[Index].Condition, specials[Index].Exponent, Exponent);
        }
        return new ProgramStep[] { Assign(result.Mantissa, Mantissa), Assign(result.Exponent, Exponent) };
    }


    // Private static methods.
    /* A product of two magnitudes below 2^30 from the five columns of its limbs' partial products, from 10^0 to
     * 10^12, each below 2^31. */
    private static LimbProduct FromColumns(IntProvider column0, IntProvider column1, IntProvider column2,
        IntProvider column3, IntProvider column4)
    {
        /* The columns with the carries of those below them added. */
        IntProvider Carried1 = Add(column1, Div(column0, LIMB));
        IntProvider Carried2 = Add(column2, Div(Carried1, LIMB));
        IntProvider High = Add(Mul(column4, LIMB), column3, Div(Carried2, LIMB));
        IntProvider Guard = Mod(Carried2, LIMB);
        /* The low nine digits straight from the columns, each first cut to what lies below 10^9: their sum stays
         * below 2.001 * 10^9, inside int, and a tree read from the carried columns would hold column 0 three
         * times and column 1 twice. */
        IntProvider Low = Mod(Add(column0, Mul(Mod(column1, TWO_LIMBS), LIMB), Mul(Mod(column2, LIMB), TWO_LIMBS)),
            MANTISSA_LIMIT);
        return new(High, Low, Guard);
    }

    /* The limb of three digits at the index given, 0 being the lowest, of a magnitude below 2^30. */
    private static IntProvider GetLimb(IntProvider value, int index)
    {
        if (value is IntConstant Known)
        {
            return (index == 2) ? (Known.Value / TWO_LIMBS) : ((Known.Value / PowerOfTen(3 * index)) % LIMB);
        }
        return index switch
        {
            0 => Mod(value, LIMB),
            1 => Mod(Div(value, LIMB), LIMB),
            _ => Div(value, TWO_LIMBS)
        };
    }
}
