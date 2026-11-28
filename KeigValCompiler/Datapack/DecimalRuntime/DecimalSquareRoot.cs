using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The square root, correctly rounded. */
internal static class DecimalSquareRoot
{
    // Internal static methods.
    /* 6 commands. With the exponent split into twice a half and a parity, the root of the value is the root of
     * the integer X = mantissa * 10^(8 + parity), which has nine digits, at the half exponent. A float square
     * root seeds it to within about 150, one Newton step on the exact residual X - s^2, built from limbs,
     * brings it within one of the root rounded, and the exact residual of that decides between it and its two
     * neighbours. No result depends on how a float rounds. */
    internal static ProviderProgram SquareRootProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Seed = new("t.s0");
        Register Root = new("t.s1");
        Register Residual = new("t.r1");
        Register RoundedMagnitude = new("t.mr");

        /* Guarded into the mantissa range, so that special values cannot make the arithmetic fail. */
        IntProvider Mantissa = Min(Max(value.Mantissa, MIN_MANTISSA), MAX_MANTISSA);
        IntProvider Exponent = ClampExponent(value.Exponent);
        IntProvider HalfExponent = FloorDiv(Exponent, 2);
        ProviderPredicate IsEven = IsEqual(FloorMod(Exponent, 2), 0);
        /* X as X div 10^9 and X mod 10^9. */
        IntProvider XHigh = If(IsEven, Div(Mantissa, 10), Mantissa);
        IntProvider XLow = If(IsEven, Mul(Mod(Mantissa, 10), MIN_MANTISSA), 0);

        IntProvider S0 = Score(Seed);
        IntProvider S1 = Score(Root);
        IntProvider R1 = Score(Residual);
        LimbProduct SeedSquare = Product(S0, S0);
        LimbProduct RootSquare = Product(S1, S1);
        /* X - s0^2, which is up to about 3e11, in float, and the Newton step it gives, rounded to the nearest
         * whole number. The step is off by far less than a hundredth, so the new root is within 0.51 of the
         * true one, and the residual below stays inside int. */
        FloatProvider SeedResidual = FloatAdd(FloatMul(FromInt(Sub(XHigh, SeedSquare.High)),
            (float)MANTISSA_LIMIT), FromInt(Sub(XLow, SeedSquare.Low)));
        FloatProvider NewtonStep = FloatDiv(SeedResidual, FloatMul(FromInt(S0), 2f));

        List<ProgramStep> Steps = new()
        {
            Assign(Seed, FromFloat(FloatSqrt(FloatMul(FromInt(Mantissa), FloatIf(IsEven,
                (float)MIN_MANTISSA, (float)MANTISSA_LIMIT))))),
            Assign(Root, Add(S0, FromFloat(FloatFloor(FloatAdd(NewtonStep, 0.5f))))),
            Assign(Residual, Add(Mul(Sub(XHigh, RootSquare.High), MANTISSA_LIMIT), XLow,
                Negate(RootSquare.Low))),
            /* X is an integer, so its root is never halfway between two: s + 1 when X - s^2 > s, s - 1 when
             * X - s^2 <= -s, and s otherwise. */
            Assign(RoundedMagnitude, If(Not(IsAtMost(R1, S1)), Add(S1, 1),
                If(IsAtMost(R1, Negate(S1)), Sub(S1, 1), S1)))
        };
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(AnyOf(IsNaN(value), IsNegative(value))),
            ReturnValue(AnyOf(IsZero(value), IsInfinity(value)), value)
        }, 1, Score(RoundedMagnitude), HalfExponent, result));
        return new("square root", Steps);
    }
}
