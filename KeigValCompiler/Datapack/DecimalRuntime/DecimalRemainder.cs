using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The truncated remainder, a - b * Truncate(a / b), which takes the sign of a, as C#'s does, and is exact. Once
 * a's exponent is at least b's, both are whole numbers of b's unit, 10^(b's exponent - 8), so the remainder is
 * one too, and being below |b| it fits nine digits. With d the difference of the exponents it is (A * 10^d) mod
 * B of the mantissas' magnitudes, worked out without the quotient, whose digits could run to two billion. */
internal static class DecimalRemainder
{
    // Static fields.
    /* Past this difference of exponents, ten is raised to it by squaring rather than taken a few digits at a
     * time, where squaring starts to cost fewer commands. Either way gives the same remainder. */
    internal const int SQUARING_THRESHOLD = 120;

    /* Digits a step of long division takes, as many as a float estimate can be trusted with. */
    private const int DIGIT_STEP = 6;

    /* The highest bit a difference of exponents can have, and so how far the tree finding it reaches. */
    private const int HIGHEST_BIT = 30;


    // Internal static methods.
    /* left % right. Up to the threshold of difference d, each step takes six digits, (R * 10^6) mod B, from a
     * float estimate of the quotient and an exact remainder: 4 commands for every six digits, the loop's test
     * among them, then 2 for the last few. Past it, the remainder is (R * (10^d mod B)) mod B, and 10^d mod B
     * is raised from the highest bit of d down, squaring it for every bit and taking ten times it for every bit
     * set, each squaring a multiplication modulo B in three stages over three digit limbs: 10 commands a bit.
     * That path is a loop which runs once, since programs have no other way to skip steps, and costs 6 commands
     * more of its own. Both paths share 11 commands to start and finish, so a remainder costs 11 plus 4 for
     * every six digits of d, or 17 plus 10 for every bit of d, 327 at the most. */
    internal static ProviderProgram RemainderProgram(DecimalOperand left, DecimalOperand right,
        DecimalRegisters result, int squaringThreshold = SQUARING_THRESHOLD)
    {
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        if (squaringThreshold < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(squaringThreshold),
                "A difference of exponents is never negative.");
        }
        Register Divisor = new("t.B");
        Register Remainder = new("t.R");
        Register Difference = new("t.d");
        Register Quotient = new("t.q");
        Register RoundedMagnitude = new("t.mr");
        Register ResultExponent = new("t.ex");
        IntProvider B = Score(Divisor);
        IntProvider R = Score(Remainder);
        IntProvider D = Score(Difference);

        /* The divisor is guarded into the mantissa range, so that special values cannot make the arithmetic
         * fail, and for them nothing is to be carried, so the difference is 0. */
        ProviderPredicate IsSpecial = AnyOf(IsNaN(left), IsNaN(right), IsInfinity(left), IsInfinity(right),
            IsZero(left), IsZero(right));
        ProviderProgram DigitStep = new("remainder digit step", new[]
        {
            Assign(Quotient, EstimateQuotient(R, PowerOfTen(DIGIT_STEP), B)),
            Assign(Remainder, ReduceOnce(ExactRemainder(R, Score(Quotient), B, DIGIT_STEP), B)),
            Assign(Difference, Sub(D, DIGIT_STEP))
        });
        List<ProgramStep> Steps = new()
        {
            Assign(Divisor, Min(Max(Abs(right.Mantissa), MIN_MANTISSA), MAX_MANTISSA)),
            Assign(Remainder, Mod(Abs(left.Mantissa), B)),
            Assign(Difference, If(IsSpecial, 0, Max(Sub(left.Exponent, right.Exponent), 0))),
            Loop(AllOf(IsAtLeast(D, DIGIT_STEP), IsAtMost(D, squaringThreshold)), DigitStep)
        };

        /* The digits left over, fewer than a step's, on the digit path only. */
        int LastTailDigits = Math.Min(DIGIT_STEP - 1, squaringThreshold);
        if (LastTailDigits >= 1)
        {
            ProviderPredicate IsTail = IsBetween(D, 1, LastTailDigits);
            Steps.Add(Assign(Quotient, If(IsTail, ByCases(1, LastTailDigits, Digits => IsAtLeast(D, Digits),
                Digits => EstimateQuotient(R, PowerOfTen(Digits), B)), 0)));
            Steps.Add(Assign(Remainder, If(IsTail, ByCases(1, LastTailDigits, Digits => IsAtLeast(D, Digits),
                Digits => ReduceOnce(ExactRemainder(R, Score(Quotient), B, Digits), B)), R)));
        }

        Steps.Add(Loop(IsAbove(D, squaringThreshold), BuildSquaring(R, B, D, Remainder, Difference)));

        Steps.Add(Assign(RoundedMagnitude, ByDigits(R, Digits => ScaleToNineDigits(R, Digits))));
        Steps.Add(Assign(ResultExponent, ByDigits(R, Digits => Sub(ClampExponent(right.Exponent),
            (Digits <= MANTISSA_DIGIT_COUNT) ? (MANTISSA_DIGIT_COUNT - Digits) : 0))));
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(left), IsNaN(right), IsInfinity(left), IsZero(right))),
            /* A smaller exponent means a smaller magnitude, and then the right operand does not go into the
             * left even once. */
            ReturnValue(AnyOf(IsInfinity(right), IsZero(left),
                Not(IsAtLeast(ClampExponent(left.Exponent), ClampExponent(right.Exponent)))), left)
        }, If(IsNegative(left), -1, 1), Score(RoundedMagnitude), Score(ResultExponent), result));
        return new("remainder", Steps);
    }


    // Private static methods.
    /* (R * 10^d) mod B by squaring, run once: the highest bit of d, found by a tree five comparisons deep, then
     * a step for every bit below it and one more, which multiplies by R instead of squaring. It leaves the
     * difference at 0, which ends the loop it runs in. */
    private static ProviderProgram BuildSquaring(IntProvider remainder, IntProvider divisor,
        IntProvider difference, Register remainderRegister, Register differenceRegister)
    {
        Register Bit = new("t.bit");
        Register Power = new("t.P");
        Register Accumulated = new("t.s");
        Register StageQuotient = new("t.mq");
        Register TimesTenQuotient = new("t.tq");
        IntProvider CurrentBit = Score(Bit);
        IntProvider P = Score(Power);

        /* The bit is moved down first, so that after the lowest one it is 0, and the step multiplies by R. */
        ProviderPredicate IsSquaring = IsAtLeast(CurrentBit, 1);
        ProviderPredicate IsBitSet = AllOf(IsSquaring, IsEqual(Mod(Div(difference, CurrentBit), 2), 1));
        List<ProgramStep> SquaringStep = new() { Assign(Bit, Div(CurrentBit, 2)) };
        SquaringStep.AddRange(MultiplyModulo(P, If(IsSquaring, P, remainder), divisor, Power, Accumulated,
            StageQuotient));
        SquaringStep.Add(Assign(TimesTenQuotient, If(IsBitSet, EstimateQuotient(P, 10f, divisor), 0)));
        SquaringStep.Add(Assign(Power, If(IsBitSet,
            ReduceOnce(ExactRemainder(P, Score(TimesTenQuotient), divisor, 1), divisor), P)));

        return new("remainder by squaring", new[]
        {
            Assign(Bit, ByCases(0, HIGHEST_BIT, Index => IsAtLeast(difference, 1 << Index),
                Index => 1 << Index)),
            /* 10 to the power of the bits of d read so far, which is only the highest, so 10^1. */
            Assign(Power, 10),
            Loop(IsAtLeast(CurrentBit, 1), new("remainder squaring step", SquaringStep)),
            Assign(remainderRegister, P),
            Assign(differenceRegister, 0)
        });
    }

    /* (x * y) mod divisor for x and y below a divisor of nine digits, in three stages over y's three digit
     * limbs from the highest, each s = (s * 1000 + x * limb) mod divisor from one float estimate and an exact
     * remainder: 6 commands. The last stage writes the target, which may be x or y, since a command reads all
     * it needs before it writes. In each stage the quotient is below 2000, so every product of it stays inside
     * int. */
    private static IEnumerable<ProgramStep> MultiplyModulo(IntProvider x, IntProvider y, IntProvider divisor,
        Register target, Register accumulated, Register quotient)
    {
        IntProvider[] Limbs = { Div(y, TWO_LIMBS), Mod(Div(y, LIMB), LIMB), Mod(y, LIMB) };
        IntProvider Sum = 0;
        IntProvider Q = Score(quotient);
        List<ProgramStep> Steps = new();
        for (int Stage = 0; Stage < Limbs.Length; Stage++)
        {
            IntProvider Limb = Limbs[Stage];
            FloatProvider Estimate = FloatDiv(FloatAdd(FloatMul(FromInt(Sum), (float)LIMB),
                FloatMul(FromInt(x), FromInt(Limb))), FromInt(divisor));
            Steps.Add(Assign(quotient, Max(FromFloat(FloatSub(Estimate, ESTIMATE_BIAS)), 0)));

            IntProvider Inner = Add(Sum, Mul(Div(x, LIMB), Limb), Negate(Mul(Q, Div(divisor, LIMB))));
            IntProvider Rest = Add(Mul(Inner, LIMB), Mul(Mod(x, LIMB), Limb),
                Negate(Mul(Q, Mod(divisor, LIMB))));
            Steps.Add(Assign((Stage == Limbs.Length - 1) ? target : accumulated, ReduceOnce(Rest, divisor)));
            Sum = Score(accumulated);
        }
        return Steps;
    }
}
