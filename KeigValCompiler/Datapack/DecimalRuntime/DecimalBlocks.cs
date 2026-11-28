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
 *   3. Floats only estimate, and exact integer arithmetic decides, so that no result depends on how a float
 *      rounds.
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

        IntProvider Column0 = Mul(Left0, Right0);
        IntProvider Column1 = Add(Mul(Left0, Right1), Mul(Left1, Right0));
        IntProvider Column2 = Add(Mul(Left0, Right2), Mul(Left1, Right1), Mul(Left2, Right0));
        IntProvider Column3 = Add(Mul(Left1, Right2), Mul(Left2, Right1));
        IntProvider Column4 = Mul(Left2, Right2);

        /* The columns with the carries of those below them added. */
        IntProvider Carried1 = Add(Column1, Div(Column0, LIMB));
        IntProvider Carried2 = Add(Column2, Div(Carried1, LIMB));
        IntProvider High = Add(Mul(Column4, LIMB), Column3, Div(Carried2, LIMB));
        IntProvider Guard = Mod(Carried2, LIMB);
        IntProvider Low = Add(Mul(Mod(Carried2, LIMB), TWO_LIMBS), Mul(Mod(Carried1, LIMB), LIMB),
            Mod(Column0, LIMB));
        return new(High, Low, Guard);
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
