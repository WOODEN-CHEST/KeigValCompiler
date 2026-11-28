using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Rounding a decimal to a whole number of a unit: one, for Truncate, Floor, Ceiling and Round, or a power of
 * ten for Round to a number of decimals. Each is 3 commands: the mantissa's digits below the unit are dropped,
 * and the kept ones stepped up by one unit where the mode asks for it. */
internal static class DecimalRounding
{
    // Static fields.
    /* A number of decimals is clamped to this on either side: one this far out already leaves every value as it
     * is, or rounds it to zero, and the exponent moved by it stays inside int. */
    private const int DECIMALS_CLAMP = EXPONENT_CLAMP + MANTISSA_DIGIT_COUNT + 1;


    // Internal static methods.
    internal static ProviderProgram RoundProgram(DecimalOperand value, DecimalRoundingMode mode,
        DecimalRegisters result) => BuildRounding(GetName(mode), value, mode, null, result);

    /* To a number of digits after the decimal point, halves away from zero; a negative number rounds to tens,
     * hundreds and so on. The value is rounded where the moved point falls, rather than moved there and back,
     * which would saturate whenever the moved value could not be held, though the result can. */
    internal static ProviderProgram RoundToDecimalsProgram(DecimalOperand value, IntProvider decimals,
        DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(decimals, nameof(decimals));
        return BuildRounding("round to decimals", value, DecimalRoundingMode.HalfAwayFromZero, decimals,
            result);
    }


    // Private static methods.
    private static ProviderProgram BuildRounding(string name, DecimalOperand value, DecimalRoundingMode mode,
        IntProvider? decimals, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register RoundedMagnitude = new("t.mr");

        IntProvider Magnitude = Abs(value.Mantissa);
        IntProvider Exponent = ClampExponent(value.Exponent);
        IntProvider? Places = (decimals == null) ? null : Min(Max(decimals, -DECIMALS_CLAMP), DECIMALS_CLAMP);
        /* The exponent counted from the unit: 0 for a value between one unit and ten. */
        IntProvider Position = (Places == null) ? Exponent : Add(Exponent, Places);
        /* How many of the mantissa's digits lie below the unit, 1 to 9 on the branch which uses them. */
        IntProvider FractionDigits = Min(Max(Sub(MANTISSA_EXPONENT, Position), 1), MANTISSA_DIGIT_COUNT);
        IntProvider Scale = Pow(10, FractionDigits);
        IntProvider Dropped = Mod(Magnitude, Scale);
        IntProvider Kept = Sub(Magnitude, Dropped);

        IntProvider Rounded = mode switch
        {
            DecimalRoundingMode.TowardsZero => Kept,
            DecimalRoundingMode.Down => If(AllOf(IsNegative(value), IsAbove(Dropped, 0)), Add(Kept, Scale),
                Kept),
            DecimalRoundingMode.Up => If(AllOf(Not(IsNegative(value)), IsAbove(Dropped, 0)), Add(Kept, Scale),
                Kept),
            _ => If(IsAtLeast(Mul(2, Dropped), Scale), Add(Kept, Scale), Kept)
        };
        /* Below a tenth of the unit nothing is kept, and a step is the whole unit, 10^9 one exponent below it,
         * which Assemble carries; nothing that small is half a unit. */
        IntProvider BelowTenth = mode switch
        {
            DecimalRoundingMode.Down => If(IsNegative(value), MANTISSA_LIMIT, 0),
            DecimalRoundingMode.Up => If(IsNegative(value), 0, MANTISSA_LIMIT),
            _ => 0
        };
        ProviderPredicate IsBelowTenth = IsBelow(Position, -1);
        IntProvider BelowTenthExponent = (Places == null) ? -1 : Sub(-1, Places);

        List<ProgramStep> Steps = new() { Assign(RoundedMagnitude, If(IsBelowTenth, BelowTenth, Rounded)) };
        Steps.AddRange(Assemble(new[]
        {
            ReturnValue(AnyOf(IsNaN(value), IsInfinity(value), IsZero(value),
                IsAtLeast(Position, MANTISSA_EXPONENT)), value)
        }, If(IsNegative(value), -1, 1), Score(RoundedMagnitude),
            If(IsBelowTenth, BelowTenthExponent, Exponent), result));
        return new(name, Steps);
    }

    private static string GetName(DecimalRoundingMode mode)
    {
        return mode switch
        {
            DecimalRoundingMode.TowardsZero => "truncate",
            DecimalRoundingMode.Down => "floor",
            DecimalRoundingMode.Up => "ceiling",
            DecimalRoundingMode.HalfAwayFromZero => "round",
            _ => throw new InvalidOperationException($"{mode} is not a rounding mode.")
        };
    }
}
