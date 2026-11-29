using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The cube root, within one unit in the last place, exact for every cube, and correctly rounded but for some
 * of the values whose roots lie within a few millionths of halfway between two results, about one value in
 * two million. */
internal static class DecimalCubeRoot
{
    // Static fields.
    /* With the exponent split into three times a third and a rest r, the root of the value is the root of
     * the integer N = |m| * 10^(16 + r), of 25 to 27 digits, at the third, and has nine digits. N is held
     * as N2 * 10^18 + N1 * 10^9, N2 being |m| div 10^(2 - r) and N1 the rest times 10^(7 + r). */
    private const int THIRDS = 3;
    private const int HIGH_SHIFT = 2;
    private const int MIDDLE_SHIFT = 7;

    /* N2's unit. */
    private const float HIGH_UNIT = 1e18f;

    /* The seed: |m| raised to 1/4 + 1/16 + ... + 1/4^6 by six nested pairs of square roots, which leaves
     * |m|^(1/3) short by |m|^(1/12288), from 1.00150 to 1.00169. This is the middle of those, 10^(17/24576),
     * within 9.4 * 10^-5 of either end, and the cube root of 10^(16 + r) takes the root of |m| to that of N.
     * One Newton step, worked out in float and added to the seed, then takes it to within about 60 units of
     * the root. The test project checks the four constants against their definitions. */
    private const int NESTED_ROOTS = 6;
    internal const float SEED_CORRECTION = 1.0015941f;
    internal const float CUBE_ROOT_OF_E16 = 215443.47f;
    internal const float CUBE_ROOT_OF_E17 = 464158.88f;
    internal const float CUBE_ROOT_OF_E18 = 1e6f;
    private const float HALF = 0.5f;


    // Internal static methods.
    /* 7 commands. The exact residual N - s^3, from limbs, gives the root's distance from that s as
     * (N - s^3) / (3 s^2), which the term after it, -(N - s^3)^2 / (9 s^5), would lower by less than
     * 4 * 10^-6 of a unit, and which is worked out in float. Rounding it gives the root rounded but where the
     * root lies within a few millionths of halfway between two results, where it may give either; of
     * 60,000,000 mantissas none further than 3.7 * 10^-6 from halfway did. A cube's root is a whole number,
     * which nothing moves. */
    internal static ProviderProgram CubeRootProgram(DecimalOperand value, DecimalRegisters result)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(result, nameof(result));
        Register Seed = new("t.s0");
        Register Root = new("t.s1");
        Register SquareHigh = new("t.h2");
        Register SquareLow = new("t.l2");
        Register RoundedMagnitude = new("t.mr");

        /* Guarded into the mantissa range, so that special values cannot make the arithmetic fail. */
        IntProvider Magnitude = Min(Max(Abs(value.Mantissa), MIN_MANTISSA), MAX_MANTISSA);
        IntProvider Exponent = ClampExponent(value.Exponent);
        IntProvider Rest = FloorMod(Exponent, THIRDS);
        IntProvider HighDivisor = Pow(10, Sub(HIGH_SHIFT, Rest));
        IntProvider N2 = Div(Magnitude, HighDivisor);
        IntProvider N1 = Mul(Mod(Magnitude, HighDivisor), Pow(10, Add(Rest, MIDDLE_SHIFT)));
        FloatProvider FloatMagnitude = FromInt(Magnitude);
        FloatProvider Radicand = FloatMul(FloatDiv(FloatMagnitude, FromInt(HighDivisor)), HIGH_UNIT);

        /* |m|^(1/4 + 1/16 + ... + 1/4^6) as the fourth root of |m| times the fourth root of |m| times ...,
         * nested. */
        FloatProvider SeedPower = FloatSqrt(FloatSqrt(FloatMagnitude));
        for (int Level = 1; Level < NESTED_ROOTS; Level++)
        {
            SeedPower = FloatSqrt(FloatSqrt(FloatMul(FloatMagnitude, SeedPower)));
        }
        FloatProvider RestRoot = FloatIf(IsEqual(Rest, 0), CUBE_ROOT_OF_E16,
            FloatIf(IsEqual(Rest, 1), CUBE_ROOT_OF_E17, CUBE_ROOT_OF_E18));

        FloatProvider S = FromInt(Score(Seed));
        FloatProvider NewtonStep = FloatDiv(FloatSub(Radicand, FloatMul(S, S, S)), FloatMul(S, S, 3f));

        IntProvider S1 = Score(Root);
        LimbProduct ByHigh = Product(Score(SquareHigh), S1);
        LimbProduct ByLow = Product(Score(SquareLow), S1);
        /* With s^2 s = (Ha 10^9 + La) 10^9 + Hb 10^9 + Lb, from the products of s^2's limbs and s,
         * N - s^3 = (N2 - Ha) 10^18 + (N1 - La - Hb) 10^9 - Lb. Lb, below 10^9, moves the distance by less than
         * 4 * 10^-8 of a unit, far less than the float which works it out is off by, and is left out. */
        FloatProvider Residual = FloatAdd(FloatMul(FromInt(Sub(N2, ByHigh.High)), HIGH_UNIT),
            FloatMul(FromInt(Sub(N1, Add(ByHigh.Low, ByLow.High))), (float)MANTISSA_LIMIT));
        FloatProvider Distance = FloatDiv(Residual, FloatMul(FromInt(S1), FromInt(S1), 3f));

        List<ProgramStep> Steps = new()
        {
            Assign(Seed, FromFloat(FloatFloor(FloatAdd(FloatMul(SeedPower, SEED_CORRECTION, RestRoot), HALF)))),
            Assign(Root, Add(Score(Seed), FromFloat(FloatFloor(FloatAdd(NewtonStep, HALF))))),
            Assign(SquareHigh, Product(S1, S1).High),
            Assign(SquareLow, Product(S1, S1).Low),
            Assign(RoundedMagnitude, Add(S1, FromFloat(FloatFloor(FloatAdd(Distance, HALF)))))
        };
        Steps.AddRange(Assemble(new[]
        {
            ReturnNaN(IsNaN(value)),
            ReturnValue(AnyOf(IsZero(value), IsInfinity(value)), value)
        }, If(IsNegative(value), -1, 1), Score(RoundedMagnitude), FloorDiv(Exponent, THIRDS), result));
        return new("cube root", Steps);
    }
}
