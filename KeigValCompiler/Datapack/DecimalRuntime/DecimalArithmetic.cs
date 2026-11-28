using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The four arithmetic operators and negation as programs, each correctly rounded, half away from zero. */
internal static class DecimalArithmetic
{
    // Static fields.
    /* How far apart two exponents can be before the smaller operand stops mattering to a sum, plus one, so that
     * the case ten apart, which can still drop a decade, is told from those beyond it. */
    private const int ALIGNMENT_LIMIT = 11;
    private const int HALF_MANTISSA_LIMIT = 500_000_000;


    // Internal static methods.
    /* -value: 2 commands. NaN is kept as it is, since its mantissa may have no opposite. */
    internal static ProviderProgram NegateProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        return new("negate", new[]
        {
            Assign(result.Mantissa, If(IsNaN(value), value.Mantissa, Negate(value.Mantissa))),
            Assign(result.Exponent, value.Exponent)
        });
    }

    /* left + right, or left - right: 7 commands. The two are aligned by the difference of their exponents, d,
     * clamped. v is the result in units of the larger one's last digit, rounded towards zero, and f / 10^d the
     * fraction of a unit below it, exactly, so that a cancelling subtraction can shift those digits back in.
     * One conditional then covers every case: a carry; cancellation when the exponents are equal or one apart,
     * which may drop any number of decades and is renormalised by the digit tree; two to nine apart, which
     * drops at most one decade; and ten or more apart, where the smaller one only matters if it takes exactly
     * 1e8 into the decade below. */
    internal static ProviderProgram AddProgram(DecimalOperand left, DecimalOperand right,
        DecimalRegisters result, bool isSubtraction)
    {
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Difference = new("t.d");
        Register Value = new("t.v");
        Register Fraction = new("t.f");
        Register RoundedMagnitude = new("t.mr");
        Register ResultExponent = new("t.ex");

        /* A subtraction adds the right operand's opposite, whose magnitude is its own, so only what depends on
         * its sign changes. Its opposite is only taken where it is not NaN. */
        IntProvider RightSign = isSubtraction ? Negate(Sign(right.Mantissa)) : Sign(right.Mantissa);
        ProviderPredicate IsSameSign = isSubtraction
            ? AnyOf(AllOf(IsAtLeast(left.Mantissa, 0), IsAtMost(right.Mantissa, 0)),
                AllOf(IsBelow(left.Mantissa, 0), IsAbove(right.Mantissa, 0)))
            : HaveSameSign(left, right);
        DecimalOperand Addend = isSubtraction ? Negated(right) : right;

        IntProvider ExponentDifference = Score(Difference);
        ProviderPredicate IsLeftHigh = IsAtLeast(ExponentDifference, 0);
        IntProvider HighMagnitude = If(IsLeftHigh, Abs(left.Mantissa), Abs(right.Mantissa));
        IntProvider LowMagnitude = If(IsLeftHigh, Abs(right.Mantissa), Abs(left.Mantissa));
        IntProvider HighExponent = If(IsLeftHigh, ClampExponent(left.Exponent), ClampExponent(right.Exponent));
        IntProvider HighSign = If(IsLeftHigh, Sign(left.Mantissa), RightSign);
        IntProvider LowSign = If(IsLeftHigh, RightSign, Sign(left.Mantissa));
        IntProvider Shift = Abs(ExponentDifference);
        IntProvider Scale = Pow(10, Min(Shift, MANTISSA_DIGIT_COUNT));
        IntProvider Aligned = Div(LowMagnitude, Scale);
        IntProvider ShiftedOut = Mod(LowMagnitude, Scale);

        List<ProgramStep> Steps = new()
        {
            Assign(Difference, Min(Max(Sub(ClampExponent(left.Exponent), ClampExponent(right.Exponent)),
                -ALIGNMENT_LIMIT), ALIGNMENT_LIMIT)),
            /* A zero operand is a special result, but would make v negative here, so v is kept at 0 or more to
             * keep the commands after it from failing. */
            Assign(Value, If(IsSameSign, Add(HighMagnitude, Aligned),
                If(IsEqual(Shift, 0), Abs(Sub(HighMagnitude, LowMagnitude)),
                    Max(Sub(Sub(HighMagnitude, Aligned), OneIf(IsAbove(ShiftedOut, 0))), 0)))),
            Assign(Fraction, If(IsSameSign, ShiftedOut, If(IsAbove(ShiftedOut, 0), Sub(Scale, ShiftedOut), 0)))
        };

        IntProvider V = Score(Value);
        IntProvider F = Score(Fraction);
        ProviderPredicate IsDecadeDropped = AllOf(Not(IsSameSign), IsEqual(Shift, MANTISSA_DIGIT_COUNT + 1),
            IsEqual(HighMagnitude, MIN_MANTISSA), IsAbove(LowMagnitude, HALF_MANTISSA_LIMIT));
        IntProvider Joined = Add(Mul(V, 10), F);
        IntProvider TenthScale = Div(Scale, 10);
        IntProvider RoundUp = OneIf(IsAtLeast(Mul(2, F), Scale));
        ProviderPredicate IsFarApart = IsAtLeast(Shift, MANTISSA_DIGIT_COUNT + 1);
        ProviderPredicate IsCarry = IsAtLeast(V, MANTISSA_LIMIT);

        Steps.Add(Assign(RoundedMagnitude, If(IsFarApart, If(IsDecadeDropped, MAX_MANTISSA, HighMagnitude),
            If(IsSameSign,
                If(IsCarry, Add(Div(V, 10), OneIf(IsAtLeast(Mod(V, 10), 5))), Add(V, RoundUp)),
                If(IsEqual(Shift, 0),
                    ByDigits(V, Digits => ScaleToNineDigits(V, Digits)),
                    If(IsAtLeast(V, MIN_MANTISSA), Add(V, RoundUp),
                        If(IsEqual(Shift, 1),
                            ByDigits(Joined, Digits => ScaleToNineDigits(Joined, Digits)),
                            Add(Mul(V, 10), Div(F, TenthScale),
                                OneIf(IsAtLeast(Mul(2, Mod(F, TenthScale)), TenthScale))))))))));

        Steps.Add(Assign(ResultExponent, If(IsFarApart, If(IsDecadeDropped, Sub(HighExponent, 1), HighExponent),
            If(IsSameSign,
                If(IsCarry, Add(HighExponent, 1), HighExponent),
                If(IsEqual(Shift, 0),
                    ByDigits(V, Digits => Sub(HighExponent, (Digits <= MANTISSA_DIGIT_COUNT)
                        ? (MANTISSA_DIGIT_COUNT - Digits) : 0)),
                    If(IsAtLeast(V, MIN_MANTISSA), HighExponent,
                        If(IsEqual(Shift, 1),
                            ByDigits(Joined, Digits => Sub(HighExponent, (Digits <= MANTISSA_DIGIT_COUNT)
                                ? (MANTISSA_DIGIT_COUNT + 1 - Digits) : 1)),
                            Sub(HighExponent, 1))))))));

        /* Only an exact cancellation can leave the smaller operand's sign. */
        IntProvider ResultSign = If(AllOf(Not(IsSameSign), IsEqual(Shift, 0),
            Not(IsAtLeast(HighMagnitude, LowMagnitude))), LowSign, HighSign);
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(left), IsNaN(right),
                AllOf(IsInfinity(left), IsInfinity(right), Not(IsSameSign)))),
            ReturnValue(IsInfinity(left), left),
            ReturnValue(IsInfinity(right), Addend),
            ReturnValue(IsZero(left), Addend),
            ReturnValue(IsZero(right), left)
        }, ResultSign, Score(RoundedMagnitude), Score(ResultExponent), result));
        return new(isSubtraction ? "subtract" : "add", Steps);
    }

    /* left * right: 5 commands. The exact product of the magnitudes from limbs gives its high nine digits and
     * the three below them, and the result rounds on the next digit, one place further down when the product
     * has only seventeen digits. */
    internal static ProviderProgram MultiplyProgram(DecimalOperand left, DecimalOperand right,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register High = new("t.hi");
        Register Guard = new("t.g");
        Register RoundedMagnitude = new("t.mr");

        LimbProduct Exact = Product(Abs(left.Mantissa), Abs(right.Mantissa));
        IntProvider HighDigits = Score(High);
        IntProvider GuardDigits = Score(Guard);
        ProviderPredicate IsEighteenDigits = IsAtLeast(HighDigits, MIN_MANTISSA);
        List<ProgramStep> Steps = new()
        {
            Assign(High, Exact.High),
            Assign(Guard, Exact.Guard),
            Assign(RoundedMagnitude, If(IsEighteenDigits, Add(HighDigits, OneIf(IsAtLeast(GuardDigits, 500))),
                Add(Mul(HighDigits, 10), Div(GuardDigits, 100), OneIf(IsAtLeast(Mod(GuardDigits, 100), 50)))))
        };

        IntProvider ResultSign = If(HaveSameSign(left, right), 1, -1);
        IntProvider Exponent = Add(ClampExponent(left.Exponent), ClampExponent(right.Exponent),
            OneIf(IsEighteenDigits));
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(left), IsNaN(right), AllOf(IsInfinity(left), IsZero(right)),
                AllOf(IsInfinity(right), IsZero(left)))),
            ReturnInfinity(AnyOf(IsInfinity(left), IsInfinity(right)), ResultSign),
            ReturnZero(AnyOf(IsZero(left), IsZero(right)))
        }, ResultSign, Score(RoundedMagnitude), Exponent, result));
        return new("multiply", Steps);
    }

    /* left / right: 7 commands. Two chunks of long division, five or six quotient digits and then three, each
     * from one float estimate and an exact remainder which corrects it; the result rounds up when twice the
     * last remainder is at least the divisor. */
    internal static ProviderProgram DivideProgram(DecimalOperand left, DecimalOperand right,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register FirstQuotient = new("t.q1");
        Register FirstRemainder = new("t.r1");
        Register SecondQuotient = new("t.q2");
        Register SecondRemainder = new("t.r2");
        Register RoundedMagnitude = new("t.mr");

        IntProvider Numerator = Abs(left.Mantissa);
        /* A zero divisor is a special result; guarding it keeps the arithmetic below from failing. */
        IntProvider Divisor = If(IsBelow(Abs(right.Mantissa), MIN_MANTISSA), MIN_MANTISSA, Abs(right.Mantissa));
        ProviderPredicate IsNumeratorLarger = IsAtLeast(Numerator, Divisor);

        IntProvider Q1 = Score(FirstQuotient);
        IntProvider R1 = Score(FirstRemainder);
        IntProvider Q2 = Score(SecondQuotient);
        IntProvider R2 = Score(SecondRemainder);
        /* N * 10^k - q1 * D, for k = 5 when the quotient starts at 1 or more and 6 when it starts below. */
        IntProvider FirstPartial = If(IsNumeratorLarger, HighRemainder(Numerator, Div(Q1, LIMB), Divisor, 5),
            HighRemainder(Numerator, Div(Q1, LIMB), Divisor, 6));
        ProviderPredicate IsRemainderOver = IsAtLeast(R2, Divisor);
        IntProvider LastRemainder = If(IsRemainderOver, Sub(R2, Divisor), R2);

        List<ProgramStep> Steps = new()
        {
            Assign(FirstQuotient, If(IsNumeratorLarger, EstimateQuotient(Numerator, 1e5f, Divisor),
                EstimateQuotient(Numerator, 1e6f, Divisor))),
            Assign(FirstRemainder, FinishRemainder(FirstPartial, Mod(Q1, LIMB), Divisor)),
            Assign(SecondQuotient, EstimateQuotient(R1, 1000f, Divisor)),
            /* R1 may be up to twice the divisor, so the second quotient may have four digits, which the low
             * part of the remainder takes whole. */
            Assign(SecondRemainder, FinishRemainder(R1, Q2, Divisor)),
            Assign(RoundedMagnitude, Add(Mul(Q1, LIMB), Q2, OneIf(IsRemainderOver),
                OneIf(IsAtLeast(Mul(2, LastRemainder), Divisor))))
        };

        IntProvider ResultSign = If(HaveSameSign(left, right), 1, -1);
        IntProvider Exponent = Sub(Sub(ClampExponent(left.Exponent), ClampExponent(right.Exponent)),
            OneIf(Not(IsNumeratorLarger)));
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(left), IsNaN(right), AllOf(IsInfinity(left), IsInfinity(right)),
                AllOf(IsZero(left), IsZero(right)))),
            ReturnInfinity(IsInfinity(left), ResultSign),
            ReturnZero(IsInfinity(right)),
            ReturnInfinity(IsZero(right), ResultSign),
            ReturnZero(IsZero(left))
        }, ResultSign, Score(RoundedMagnitude), Exponent, result));
        return new("divide", Steps);
    }
}
