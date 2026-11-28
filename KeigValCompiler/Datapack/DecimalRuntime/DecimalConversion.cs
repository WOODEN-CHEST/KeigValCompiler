using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Decimals made from ints and parts, turned into ints, and moved by powers of ten. */
internal static class DecimalConversion
{
    // Static fields.
    /* Normalising moves an exponent by -8 to +1, so an exponent clamped to this still saturates as it would
     * have. */
    private const int NORMALIZED_EXPONENT_CLAMP = EXPONENT_CLAMP + MANTISSA_DIGIT_COUNT + 1;
    private const int TENTH_OF_INT_MAX = int.MaxValue / 10;


    // Internal static methods.
    /* A decimal from any mantissa and any exponent, as TwoIntDecimal.FromComponents builds one: 4 commands. The
     * mantissa is normalised to nine digits, a tenth digit rounding half away from zero, and an exponent
     * outside the usable range saturates to an infinity or to zero. int.MinValue has no opposite, so its
     * magnitude saturates to int.MaxValue, which rounds to the same nine digits. The exponent is clamped first,
     * to a range wide enough that normalising, which moves it by -8 to +1, cannot bring it back into the usable
     * range. */
    internal static ProviderProgram NormalizeProgram(IntProvider mantissa, IntProvider exponent,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(mantissa, nameof(mantissa));
        ArgumentNullException.ThrowIfNull(exponent, nameof(exponent));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register RoundedMagnitude = new("t.mr");
        Register ResultExponent = new("t.ex");

        IntProvider Magnitude = Abs(Max(mantissa, -int.MaxValue));
        /* A constant exponent inside the clamp, as an int's is, is worked into each leaf here instead. */
        IntProvider ClampedExponent = Min(Max(exponent, -NORMALIZED_EXPONENT_CLAMP), NORMALIZED_EXPONENT_CLAMP);
        Func<int, IntProvider> GetExponent = Digits => Add(ClampedExponent, Digits - MANTISSA_DIGIT_COUNT);
        if ((exponent is IntConstant Known) && (Known.Value >= -NORMALIZED_EXPONENT_CLAMP)
            && (Known.Value <= NORMALIZED_EXPONENT_CLAMP))
        {
            GetExponent = Digits => Known.Value + Digits - MANTISSA_DIGIT_COUNT;
        }
        List<ProgramStep> Steps = new()
        {
            Assign(RoundedMagnitude, ByDigits(Magnitude, Digits => (Digits <= MANTISSA_DIGIT_COUNT)
                ? ScaleToNineDigits(Magnitude, Digits)
                : Add(Div(Magnitude, 10), OneIf(IsAtLeast(Mod(Magnitude, 10), 5))))),
            Assign(ResultExponent, ByDigits(Magnitude, GetExponent))
        };
        Steps.AddRange(Assemble(Array.Empty<DecimalSpecialResult>(), If(IsBelow(mantissa, 0), -1, 1),
            Score(RoundedMagnitude), Score(ResultExponent), result));
        return new("normalize", Steps);
    }

    /* An int as a decimal, a tenth digit rounding half away from zero: 4 commands. */
    internal static ProviderProgram FromIntProgram(IntProvider value, DecimalRegisters result) =>
        NormalizeProgram(value, MANTISSA_EXPONENT, result);

    /* A decimal truncated to an int: 1 command. A value beyond int's range saturates to int.MinValue or
     * int.MaxValue, and NaN and the infinities give 0, as TwoIntDecimal's explicit conversion does. */
    internal static IntProvider ToInt(DecimalOperand value)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        IntProvider Magnitude = Abs(value.Mantissa);
        IntProvider Exponent = ClampExponent(value.Exponent);
        IntProvider Saturated = If(IsNegative(value), int.MinValue, int.MaxValue);
        /* With an exponent of 9 the mantissa takes one more digit, which may not fit. */
        IntProvider Truncated = If(IsEqual(Exponent, MANTISSA_DIGIT_COUNT),
            If(IsAbove(Magnitude, TENTH_OF_INT_MAX), Saturated, Mul(Sign(value.Mantissa), Magnitude, 10)),
            Mul(Sign(value.Mantissa),
                Div(Magnitude, Pow(10, Min(Max(Sub(MANTISSA_EXPONENT, Exponent), 0), MANTISSA_DIGIT_COUNT)))));
        return If(AnyOf(IsNaN(value), IsInfinity(value), IsZero(value), IsBelow(Exponent, 0)), 0,
            If(IsAbove(Exponent, MANTISSA_DIGIT_COUNT), Saturated, Truncated));
    }

    /* value * 10^power, which is exact whenever the result can be held at all: 2 commands. The power may be any
     * int, so it is compared with the room the exponent has left on either side rather than added to it; for a
     * finite value both rooms are inside int, and a power within them adds without leaving the usable range. */
    internal static ProviderProgram ScaleProgram(DecimalOperand value, IntProvider power,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(power, nameof(power));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        ProviderPredicate IsUnchanged = AnyOf(IsNaN(value), IsInfinity(value), IsZero(value));
        ProviderPredicate IsOverflow = IsAtLeast(power, Add(Sub(MAX_EXPONENT, value.Exponent), 1));
        ProviderPredicate IsUnderflow = IsAtMost(power, Sub(Sub(MIN_EXPONENT, value.Exponent), 1));
        return new("scale by a power of ten", new[]
        {
            Assign(result.Mantissa, If(IsUnchanged, value.Mantissa, If(IsOverflow, Mul(Sign(value.Mantissa),
                MAX_MANTISSA), If(IsUnderflow, 0, value.Mantissa)))),
            Assign(result.Exponent, If(IsUnchanged, value.Exponent, If(IsOverflow, INFINITY_EXPONENT,
                If(IsUnderflow, 0, Add(value.Exponent, power)))))
        });
    }
}
