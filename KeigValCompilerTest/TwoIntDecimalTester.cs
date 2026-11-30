using System.Numerics;
using System.Reflection;
using KeigValCompiler.Datapack.DecimalRuntime;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Semantician;

namespace KeigValCompilerTest;

/* Checks TwoIntDecimal, the specification of the runtime's decimal arithmetic, whose operations run as decimal
 * programs of number providers, against ExactDecimal's exact arithmetic: every operation on random operands and
 * on every pair of special and extreme values, correctly rounded half away from zero where it rounds and exact
 * where it does not, and Cbrt, RootN, Pow, Exp10, Exp, the logarithms, the trigonometric functions and their
 * inverses and the hyperbolic functions against FaithfulDecimal's values to sixty digits, which they have to
 * lie within a bound of, the largest error found for each and a little more, from 0.5001 units for Cbrt to
 * 0.85 for the trigonometric functions, and match where they are exact. A program that fails a command or
 * swallows an error makes TwoIntDecimal throw, which counts as a failure, so every case also checks that.
 * Then named cases of earlier errors and of the edges of each program, the number of commands each program
 * takes, that no two registers of a program share a name and that every table one looks up is written, the
 * remainder across every difference of exponents the format allows, which values are odd integers, the sign Pow
 * gives a negative base, and that multiplying by a power of ten saturates however far out of range it goes.
 * Random operands come from a fixed seed, so that a failure repeats. */
internal class TwoIntDecimalTester : ICodeTester
{
    // Static fields.
    private const int RANDOM_SEED = 20261127;

    /* Cases for each random check, sized to keep the run quick: in a debug build an operation costs a few
     * microseconds, and a remainder far past the squaring threshold about two hundred. */
    private const int RANDOM_CASE_COUNT = 4_000;
    private const int RANDOM_REMAINDER_COUNT = 1_500;

    private const int LONG_DIFFERENCE_LIMIT = 2_000;
    private const int MISMATCHES_SHOWN = 5;

    /* Exponents a sum's random second operand may be from its first's. */
    private const int ADDEND_EXPONENT_SPREAD = 12;
    private const int HALF_MANTISSA_LIMIT = 500_000_000;

    /* Cases for each function which approximates, fewer than for the operations, since working out each exact
     * value to sixty digits takes far longer than the operation. */
    private const int RANDOM_APPROXIMATION_COUNT = 2_000;
    private const int APPROXIMATION_SEED = RANDOM_SEED + 1;
    private const int LOGARITHM_SEED = RANDOM_SEED + 2;
    private const int LOGARITHM_WITH_BASE_SEED = RANDOM_SEED + 3;
    private const int NEAR_ONE_PAIR_COUNT = 500;
    private const int NEAR_ONE_POWER_COUNT = 300;
    private const int NEAR_ONE_POWER_OFFSET = 20;
    private const int CUBE_ROOT_SEED = RANDOM_SEED + 5;
    private const int ROOT_SEED = RANDOM_SEED + 6;
    private const int POWER_SEED = RANDOM_SEED + 7;
    private const int TRIGONOMETRY_SEED = RANDOM_SEED + 9;
    private const int ARC_SEED = RANDOM_SEED + 10;
    private const int HYPERBOLIC_SEED = RANDOM_SEED + 11;

    /* Pairs for Log with a base near the logarithms' step at 0.95238, where R goes from 10 to 11, as mantissas
     * from 0.95 to 0.955 at the exponent -1: |u| is above 0.04 there and the logarithm small, so that its float
     * terms weigh most. */
    private const int NEAR_STEP_PAIR_COUNT = 500;
    private const int NEAR_STEP_START = 950_000_000;
    private const int NEAR_STEP_END = 955_000_000;

    /* How far from the exact value, in units of the last digit, ten's and e's powers may lie: the largest error
     * found, and a little more, so that a change which loses accuracy fails here even while it stays within one
     * unit. Where a function's error is largest, in a band of values where the float terms are largest for the
     * result's last digit, every value of the band was tried; elsewhere samples were. For the exponentials
     * 0.71 and 0.72, at small negative powers, whose results lie just below 1, and 0.66 and 0.70 of every value
     * from 0.999 to 1 and from 2.3 to ln 10, whose results lie just below ten. */
    private const double MAX_EXPONENTIAL_ERROR = 0.8;

    /* The same for the logarithms: 0.56, 0.66 and 0.72 for log10, ln and log2, of every value from 0.948 to
     * 0.958, where the reduced value is largest and the result small. */
    private const double MAX_LOGARITHM_ERROR = 0.8;

    /* And for Log with a base: 0.51, the largest of 300,000 pairs, and below 0.55 on 150,000 more either side
     * of the logarithms' step at 0.95238, where both are smallest for their float terms. */
    private const double MAX_LOGARITHM_WITH_BASE_ERROR = 0.6;

    /* And for Cbrt, which rounds correctly but where the root lies within a few millionths of halfway:
     * 0.500004, measured on 60,000,000 mantissas, and a little more. */
    private const double MAX_CUBE_ROOT_ERROR = 0.5001;

    /* And for RootN: 0.69, the largest of 300,000 cases, Exp10's own, whose core reaches 0.72. */
    private const double MAX_ROOT_ERROR = 0.8;

    /* And for Pow: 0.67, the largest of 300,000 cases, through Exp10's core too. */
    private const double MAX_POWER_ERROR = 0.8;

    /* And for Sin, Cos and Tan: 0.78, 0.75 and 0.78, of every value whose reduced angle lies from 0.0695 to
     * 0.0735, where h is largest and the result below 0.1, and for Cos of 6.9 million angles of every decade
     * reduced into it; the core's sum before rounding was within 0.3 of a unit there, so that none reaches
     * 0.8. */
    private const double MAX_TRIGONOMETRIC_ERROR = 0.85;

    /* And for Atan, Asin and Acos: 0.68, 0.69 and 0.65, of every value whose angle lies from 0.05 to 0.056,
     * where u is largest and the result below 0.1; Atan2 works through Atan's core and has its 0.68 too, as at
     * (0.0500675935, 1). */
    private const double MAX_ARC_ERROR = 0.75;

    /* And for Sinh, Cosh and Tanh: 0.63, 0.52 and 0.63, of every other value from 0.055 to 0.07, either side of
     * 1/16, where h is largest and the result below 0.1, and of 1,000,000 cases each elsewhere. */
    private const double MAX_HYPERBOLIC_ERROR = 0.7;

    /* An angle's quarter turns, at most those of the largest angle below 10^9, and those of the two whose
     * reduced angles lie nearest 0: 534,483,448, the nearest for its quarter turns, and 65,740,890.9, the
     * nearest of all. pi/4 in units of 10^-9. */
    private const int MOST_QUARTER_TURNS = 636_619_772;
    private static readonly int[] WORST_QUARTER_TURNS = { 340_262_731, 41_851_951 };
    private const int QUARTER_PI_UNITS = 785_398_163;

    /* A tenth in units of 10^-9, the step of the arc tangents' table; how far below 1 a ratio near it lies, at
     * most, in the same units; and sqrt(1/2) in them. */
    private const int TENTH_UNITS = 100_000_000;
    private const int NEAR_ONE_UNITS = 10_000;
    private const int HALF_ROOT_TWO_UNITS = 707_106_781;

    /* Two decades apart the step of the arc tangents' table changes at t = 1/20, where a float ratio of
     * mantissas near 10^9 and 2 * 10^8 could land on the wrong side of it: mantissas from 10^9 down to these,
     * against those either side of 2 * 10^8. */
    private const int STEP_BOUNDARY_LARGE_END = 999_999_700;
    private const int STEP_BOUNDARY_LARGE_STRIDE = 3;
    private const int STEP_BOUNDARY_SMALL_START = 199_999_970;
    private const int STEP_BOUNDARY_SMALL_END = 200_000_030;
    private const int STEP_BOUNDARY_SMALL_STRIDE = 2;
    private const int STEP_BOUNDARY_DECADES = 2;

    /* A step of the hyperbolic tables, 1/8, in units of 10^-8, and ln 10; and the values from 0.05 to 0.075,
     * either side of 1/16, where the errors are largest, as mantissas of the exponent -2. */
    private const int HYPERBOLIC_STEP_UNITS = 12_500_000;
    private const double LN_10 = 2.302585092994046;
    private const int NEAR_FIRST_STEP_START = 500_000_000;
    private const int NEAR_FIRST_STEP_SPAN = 250_000_000;
    private const int NEAR_FIRST_STEP_EXPONENT = -2;

    /* The sixty-fourths an exponential's tables step by, in units of 10^-9, and the mantissas near the end of
     * ten's range, at an exponent of eight, and of e's, at an exponent of nine. */
    private const int POWER_STEPS = DecimalTables.POWER_OF_TEN_STEPS;
    private const int POWER_STEP = TwoIntDecimal.MANTISSA_LIMIT / POWER_STEPS;
    private const int TEN_RANGE_START = 990_000_000;
    private const int NATURAL_RANGE_START = 220_000_000;
    private const int NATURAL_RANGE_END = 240_000_000;

    /* A logarithm's steps, round(10^10 / m) from 10 to 100, change at m = 2 * 10^10 / (2R + 1); powers of two
     * have nine digits from 2^-12 to 2^29. */
    private const long DOUBLE_STEP_NUMERATOR = 20_000_000_000;
    private const int LOWEST_POWER_OF_TWO = -12;
    private const int HIGHEST_POWER_OF_TWO = 29;
    /* A root's degrees: those with an exact root of nine digits run up to 29, as 2^29 does, and from 10^9 on a
     * degree is split for the long division, so the degrees either side of that and the largest are edges. */
    private const int HIGHEST_EXACT_ROOT_DEGREE = 29;
    private const int LARGE_ROOT_DEGREE = 1_000_000_000;
    private static readonly int[] ROOT_EDGE_DEGREES =
    {
        LARGE_ROOT_DEGREE - 1, LARGE_ROOT_DEGREE, LARGE_ROOT_DEGREE + 1, int.MaxValue - 1, int.MaxValue
    };

    /* A power's z = y log10|x| saturates from 10^9; the second reduction's steps change at u = (c + 0.5) / 1000
     * for c from -48 to 47. */
    private static readonly TwoIntDecimal POWER_RANGE = TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA,
        TwoIntDecimal.MANTISSA_DIGIT_COUNT);
    private const int FINE_STEP_BOUNDARY_SCALE = 2_000;

    private static readonly int[] LOGARITHM_EDGE_MANTISSAS =
    {
        TwoIntDecimal.MIN_MANTISSA, TwoIntDecimal.MIN_MANTISSA + 1, TwoIntDecimal.MAX_MANTISSA,
        TwoIntDecimal.MAX_MANTISSA - 1, 500_000_000, 316_227_766, 316_227_767, 271_828_183, 200_000_000
    };


    // Fields.
    public string Name => "TwoIntDecimal";


    // Private static methods.
    /* Expectations. Each runs an operation, which throws if its program failed or swallowed an error, and
     * records where it gave something else. */
    private static void Expect(List<string> mismatches, Func<string> describe, Func<TwoIntDecimal> operation,
        (int Mantissa, int Exponent) expected)
    {
        try
        {
            TwoIntDecimal Actual = operation();
            if ((Actual.Mantissa != expected.Mantissa) || (Actual.Exponent != expected.Exponent))
            {
                mismatches.Add($"{describe()} gave {Describe(Actual)}, not "
                    + $"({expected.Mantissa}, {expected.Exponent})");
            }
        }
        catch (InvalidOperationException Error)
        {
            mismatches.Add($"{describe()} failed: {Error.Message}");
        }
    }

    /* A function which approximates has to give either nine digit neighbour of the exact value, which are one
     * and the same where the exact value is one, and lie no further from it than the error measured for it. */
    private static void ExpectFaithful(List<string> mismatches, Func<string> describe,
        Func<TwoIntDecimal> operation, FaithfulRange expected, double maxError)
    {
        try
        {
            TwoIntDecimal Actual = operation();
            double? Error = expected.GetError(Parts(Actual));
            if ((Error == null) || (Error > maxError))
            {
                string Distance = (Error == null) ? string.Empty : $", {Error:F3} units off";
                mismatches.Add($"{describe()} gave {Describe(Actual)}{Distance}, not "
                    + $"({expected.Lower.Mantissa}, {expected.Lower.Exponent}) or ({expected.Upper.Mantissa}, "
                    + $"{expected.Upper.Exponent}) within {maxError} units");
            }
        }
        catch (InvalidOperationException Failure)
        {
            mismatches.Add($"{describe()} failed: {Failure.Message}");
        }
    }

    private static void ExpectInt(List<string> mismatches, Func<string> describe, Func<int> operation,
        int expected)
    {
        try
        {
            int Actual = operation();
            if (Actual != expected)
            {
                mismatches.Add($"{describe()} gave {Actual}, not {expected}");
            }
        }
        catch (InvalidOperationException Error)
        {
            mismatches.Add($"{describe()} failed: {Error.Message}");
        }
    }

    /* The six comparison operators, which are false wherever NaN is compared. */
    private static void ExpectOrdering(List<string> mismatches, TwoIntDecimal left, TwoIntDecimal right)
    {
        int? Order = ExactDecimal.Compare(Parts(left), Parts(right));
        (string Symbol, Func<bool> Operation, bool Expected)[] Operators = new (string, Func<bool>, bool)[]
        {
            ("==", () => left == right, Order == 0),
            ("!=", () => left != right, Order != 0),
            ("<", () => left < right, Order < 0),
            ("<=", () => left <= right, Order <= 0),
            (">", () => left > right, Order > 0),
            (">=", () => left >= right, Order >= 0)
        };
        foreach ((string Symbol, Func<bool> Operation, bool Expected) in Operators)
        {
            ExpectInt(mismatches, () => $"{Describe(left)} {Symbol} {Describe(right)}",
                () => Operation() ? 1 : 0, Expected ? 1 : 0);
        }
    }

    /* Random operands. */
    /* The operands the research prototype found hardest for a sum: close in exponent; cancelling, at the same
     * exponent or one apart; opposites; and a larger one at or just above 1e8 with a smaller one eight to
     * twelve digits below it, where rounding after the alignment can drop a decade. The signs of a cancelling
     * pair are random, so that half of them cancel when added and the others when subtracted. */
    private static (TwoIntDecimal Left, TwoIntDecimal Right) NextAddends(DecimalGenerator generator)
    {
        TwoIntDecimal Left = generator.NextDecimal();
        int Choice = generator.Next(0, 10);
        if (Choice < 4)
        {
            return (Left, generator.NextNear(Left, ADDEND_EXPONENT_SPREAD));
        }
        if ((Choice < 7) && TwoIntDecimal.IsFinite(Left) && !TwoIntDecimal.IsZero(Left))
        {
            int Shift = generator.Next(-1, 2);
            if (Shift == 0)
            {
                long Mantissa = (WithRandomSign(generator, 1) * (long)Left.Mantissa)
                    + ((generator.Next(0, 4) == 0) ? generator.Next(-3, 4) : generator.Next(-1000, 1001));
                long Magnitude = Math.Abs(Mantissa);
                bool IsValid = (Magnitude >= TwoIntDecimal.MIN_MANTISSA)
                    && (Magnitude <= TwoIntDecimal.MAX_MANTISSA);
                return (Left, IsValid ? TwoIntDecimal.FromComponents((int)Mantissa, Left.Exponent)
                    : generator.NextNear(Left, 2));
            }

            /* One exponent apart, a magnitude just above 1e8 against one just below 1e9 a decade lower, so that
             * all but their last few digits cancel. */
            int Exponent = generator.Next(-30, 30);
            TwoIntDecimal Larger = TwoIntDecimal.FromComponents(WithRandomSign(generator,
                TwoIntDecimal.MIN_MANTISSA + generator.Next(0, 1000)), Exponent);
            TwoIntDecimal Smaller = TwoIntDecimal.FromComponents(WithRandomSign(generator,
                TwoIntDecimal.MAX_MANTISSA - generator.Next(0, 10_000)), Exponent - 1);
            return (Shift > 0) ? (Larger, Smaller) : (Smaller, Larger);
        }
        if ((Choice < 8) && TwoIntDecimal.IsFinite(Left))
        {
            return (Left, TwoIntDecimal.FromComponents(-Left.Mantissa, Left.Exponent));
        }
        if (Choice < 9)
        {
            int High = TwoIntDecimal.MIN_MANTISSA + ((generator.Next(0, 2) == 0) ? 0 : generator.Next(0, 3));
            int Low = (generator.Next(0, 4) == 0) ? (HALF_MANTISSA_LIMIT + generator.Next(-1, 2))
                : generator.Next(TwoIntDecimal.MIN_MANTISSA, TwoIntDecimal.MAX_MANTISSA + 1);
            int Exponent = generator.Next(-30, 30);
            return (TwoIntDecimal.FromComponents(WithRandomSign(generator, High), Exponent),
                TwoIntDecimal.FromComponents(WithRandomSign(generator, Low), Exponent - generator.Next(8, 13)));
        }
        return (Left, generator.NextDecimal());
    }

    private static int WithRandomSign(DecimalGenerator generator, int magnitude) =>
        (generator.Next(0, 2) == 0) ? magnitude : -magnitude;

    /* Powers weighted towards what breaks an exponential: any value; a fraction just either side of a
     * sixty-fourth, where its tables' steps meet; whole numbers, at which ten's powers are exact; tiny powers;
     * powers near the end of the range, which is ten digits for ten and about 2.3e9 for e; and negative
     * fractions. */
    private static TwoIntDecimal NextPower(DecimalGenerator generator, bool isNatural)
    {
        int Choice = generator.Next(0, 100);
        if (Choice < 30)
        {
            return generator.NextDecimal();
        }
        if (Choice < 50)
        {
            long Offset = generator.Next(0, 3) switch
            {
                0 => generator.Next(-3, 4),
                1 => generator.Next(-1000, 1001),
                _ => generator.Next(-1_000_000, 1_000_001)
            };
            long Units = (generator.Next(-60, 61) * (long)TwoIntDecimal.MANTISSA_LIMIT)
                + (generator.Next(0, POWER_STEPS + 1) * (long)POWER_STEP) + Offset;
            (int Mantissa, int Exponent) = ExactDecimal.RoundToNineDigits(Units,
                -TwoIntDecimal.MANTISSA_DIGIT_COUNT);
            return TwoIntDecimal.FromComponents(Mantissa, Exponent);
        }
        if (Choice < 65)
        {
            int Whole = WithRandomSign(generator, generator.Next(1, int.MaxValue))
                / DecimalBlocks.PowerOfTen(generator.Next(0, TwoIntDecimal.MANTISSA_DIGIT_COUNT));
            return TwoIntDecimal.FromComponents(Whole, TwoIntDecimal.MANTISSA_EXPONENT);
        }
        if (Choice < 72)
        {
            return TwoIntDecimal.FromComponents(generator.NextMantissa(), generator.Next(-25, -10));
        }
        if (Choice < 85)
        {
            int Magnitude = isNatural ? generator.Next(NATURAL_RANGE_START, NATURAL_RANGE_END)
                : generator.Next(TEN_RANGE_START, TwoIntDecimal.MAX_MANTISSA + 1);
            return TwoIntDecimal.FromComponents(WithRandomSign(generator, Magnitude),
                isNatural ? TwoIntDecimal.MANTISSA_DIGIT_COUNT : TwoIntDecimal.MANTISSA_EXPONENT);
        }
        return TwoIntDecimal.FromComponents(-Math.Abs(generator.NextMantissa()), generator.Next(-10, 0));
    }

    /* Values weighted towards what breaks a logarithm: any value; values just above and just below 1, whose
     * results are tiny; either side of where a step changes; powers of ten, and of two, whose logarithms in
     * base ten and two are exact; the ends of the exponent's range; and edge mantissas. */
    private static TwoIntDecimal NextLogarithmArgument(DecimalGenerator generator)
    {
        int Choice = generator.Next(0, 100);
        if (Choice < 20)
        {
            return TwoIntDecimal.FromComponents(Math.Abs(generator.NextMantissa()), generator.Next(-30, 31));
        }
        if (Choice < 28)
        {
            return TwoIntDecimal.FromComponents(Math.Abs(generator.NextMantissa()),
                generator.Next(TwoIntDecimal.MIN_EXPONENT, TwoIntDecimal.MAX_EXPONENT + 1));
        }
        if (Choice < 58)
        {
            int Offset = generator.Next(0, 4) switch
            {
                0 => generator.Next(1, 100),
                1 => generator.Next(1, 100_000),
                2 => generator.Next(1, 10_000_000),
                _ => generator.Next(1, 50_000_000)
            };
            return (Choice < 43) ? TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA + Offset, 0)
                : TwoIntDecimal.FromComponents(TwoIntDecimal.MANTISSA_LIMIT - Offset, -1);
        }
        if (Choice < 70)
        {
            long Divisor = (2L * generator.Next(DecimalTables.LOGARITHM_FIRST_STEP,
                DecimalTables.LOGARITHM_LAST_STEP)) + 1;
            long Boundary = (DOUBLE_STEP_NUMERATOR + (Divisor / 2)) / Divisor;
            int Mantissa = (int)Math.Clamp(Boundary + generator.Next(-20, 21), TwoIntDecimal.MIN_MANTISSA,
                TwoIntDecimal.MAX_MANTISSA);
            return TwoIntDecimal.FromComponents(Mantissa, generator.Next(-3, 4));
        }
        if (Choice < 76)
        {
            return TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA, generator.Next(-40, 41));
        }
        if (Choice < 84)
        {
            int Power = generator.Next(LOWEST_POWER_OF_TWO, HIGHEST_POWER_OF_TWO + 1);
            (int Mantissa, int Exponent) = (Power >= 0)
                ? ExactDecimal.RoundToNineDigits(BigInteger.Pow(2, Power), 0)
                : ExactDecimal.RoundToNineDigits(BigInteger.Pow(5, -Power), Power);
            return TwoIntDecimal.FromComponents(Mantissa, Exponent);
        }
        if (Choice < 92)
        {
            int Exponent = (generator.Next(0, 2) == 0) ? (TwoIntDecimal.MAX_EXPONENT - generator.Next(0, 3))
                : (TwoIntDecimal.MIN_EXPONENT + generator.Next(0, 3));
            return TwoIntDecimal.FromComponents(Math.Abs(generator.NextMantissa()), Exponent);
        }
        int Edge = LOGARITHM_EDGE_MANTISSAS[generator.Next(0, LOGARITHM_EDGE_MANTISSAS.Length)];
        return TwoIntDecimal.FromComponents(Edge, generator.Next(-2, 3));
    }

    /* Degrees of either sign: small ones, middling and large ones, and the edges. */
    private static int NextRootDegree(DecimalGenerator generator)
    {
        int Magnitude = generator.Next(0, 10) switch
        {
            < 5 => generator.Next(1, HIGHEST_EXACT_ROOT_DEGREE + 1),
            < 7 => generator.Next(HIGHEST_EXACT_ROOT_DEGREE + 1, 1_000_001),
            7 => generator.Next(1_000_001, LARGE_ROOT_DEGREE),
            8 => generator.Next(LARGE_ROOT_DEGREE, int.MaxValue),
            _ => ROOT_EDGE_DEGREES[generator.Next(0, ROOT_EDGE_DEGREES.Length)]
        };
        return WithRandomSign(generator, Magnitude);
    }

    /* A value with an exact root, k^n of at most nine digits times 10^(n j), whose root of degree n is
     * k * 10^j, and that degree, of either sign. */
    private static (TwoIntDecimal Value, int Degree) NextExactRoot(DecimalGenerator generator)
    {
        int Degree = generator.Next(2, HIGHEST_EXACT_ROOT_DEGREE + 1);
        int Largest = 2;
        while (BigInteger.Pow(Largest + 1, Degree) <= TwoIntDecimal.MAX_MANTISSA)
        {
            Largest++;
        }
        (int Mantissa, int Exponent) = ExactDecimal.RoundToNineDigits(
            BigInteger.Pow(generator.Next(2, Largest + 1), Degree), Degree * generator.Next(-3, 4));
        return (TwoIntDecimal.FromComponents(Mantissa, Exponent), WithRandomSign(generator, Degree));
    }

    /* A value and a power for Pow, weighted towards what breaks it: any value to any power, and to a whole
     * power, of either sign; values near 1; values either side of the second reduction's steps; and any value,
     * each of those with a power which takes z = y log10|x| up to near either end of the range; exact results;
     * and tiny and huge powers. A power aimed at a z comes from Log10 and division, which are the same on every
     * machine, where Math's are not. */
    private static (TwoIntDecimal Value, TwoIntDecimal Power) NextPowArgument(DecimalGenerator generator)
    {
        int Choice = generator.Next(0, 100);
        TwoIntDecimal Value = TwoIntDecimal.FromComponents(Math.Abs(generator.NextMantissa()),
            generator.Next(-5, 6));
        if (Choice < 15)
        {
            return (Value, generator.NextDecimal(false));
        }
        if (Choice < 25)
        {
            TwoIntDecimal Whole = TwoIntDecimal.FromComponents(
                WithRandomSign(generator, generator.Next(1, 1_000)), TwoIntDecimal.MANTISSA_EXPONENT);
            return ((generator.Next(0, 2) == 0) ? Value : -Value, Whole);
        }
        if (Choice < 70)
        {
            if (Choice < 40)
            {
                int Offset = generator.Next(0, 4) switch
                {
                    0 => generator.Next(1, 100),
                    1 => generator.Next(1, 100_000),
                    2 => generator.Next(1, 10_000_000),
                    _ => generator.Next(1, 50_000_000)
                };
                Value = (generator.Next(0, 2) == 0) ? TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA
                    + Offset, 0) : TwoIntDecimal.FromComponents(TwoIntDecimal.MANTISSA_LIMIT - Offset, -1);
            }
            else if (Choice < 52)
            {
                int Step = generator.Next(DecimalTables.FIRST_FINE_STEP, DecimalTables.LAST_FINE_STEP);
                long Boundary = (TwoIntDecimal.MIN_MANTISSA * (FINE_STEP_BOUNDARY_SCALE + (2L * Step) + 1))
                    / FINE_STEP_BOUNDARY_SCALE;
                int Mantissa = (int)Math.Clamp(Boundary + generator.Next(-30, 31), TwoIntDecimal.MIN_MANTISSA,
                    TwoIntDecimal.MAX_MANTISSA);
                Value = TwoIntDecimal.FromComponents(Mantissa, 0);
            }
            else if (generator.Next(0, 3) == 0)
            {
                Value = TwoIntDecimal.FromComponents(Math.Abs(generator.NextMantissa()),
                    generator.NextExponent());
            }
            /* z from 10^-3 up to the end of the range, either way, of a hundredth the time just short of it. */
            TwoIntDecimal Target = (generator.Next(0, 4) == 0) ? (POWER_RANGE
                - TwoIntDecimal.FromComponents(Math.Abs(generator.NextMantissa()), generator.Next(-3, 7)))
                : TwoIntDecimal.FromComponents(Math.Abs(generator.NextMantissa()), generator.Next(-3, 9));
            TwoIntDecimal Logarithm = TwoIntDecimal.Abs(TwoIntDecimalMath.Log10(Value));
            if (TwoIntDecimal.IsZero(Logarithm))
            {
                return (Value, generator.NextDecimal(false));
            }
            TwoIntDecimal Power = Target / Logarithm;
            return (Value, (generator.Next(0, 2) == 0) ? Power : -Power);
        }
        if (Choice < 85)
        {
            /* k^n of k from 2 to 9, to a whole power or to the reciprocal of one, or a power of ten to a whole
             * or half power. */
            int Degree = generator.Next(2, HIGHEST_EXACT_ROOT_DEGREE + 1);
            int Root = generator.Next(2, 10);
            if (generator.Next(0, 3) == 0)
            {
                TwoIntDecimal Ten = TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA,
                    generator.Next(-20, 21));
                return (Ten, TwoIntDecimal.FromComponents(WithRandomSign(generator, generator.Next(1, 61)) * 5,
                    TwoIntDecimal.MANTISSA_EXPONENT - 1));
            }
            BigInteger Power = BigInteger.Pow(Root, Degree);
            if ((Power <= TwoIntDecimal.MAX_MANTISSA) && (generator.Next(0, 2) == 0))
            {
                (int Mantissa, int Exponent) = ExactDecimal.RoundToNineDigits(Power, 0);
                return (TwoIntDecimal.FromComponents(Mantissa, Exponent), TwoIntDecimal.One
                    / TwoIntDecimal.FromComponents(Degree * TwoIntDecimal.MIN_MANTISSA / 10, 0));
            }
            TwoIntDecimal Base = TwoIntDecimal.FromComponents(Root * TwoIntDecimal.MIN_MANTISSA, 0);
            return ((generator.Next(0, 3) == 0) ? -Base : Base, TwoIntDecimal.FromComponents(
                WithRandomSign(generator, Degree * TwoIntDecimal.MIN_MANTISSA / 10), 1));
        }
        int PowerExponent = (generator.Next(0, 2) == 0) ? generator.Next(-40, -8) : generator.Next(10, 40);
        return (Value, TwoIntDecimal.FromComponents(generator.NextMantissa(), PowerExponent));
    }

    /* Angles weighted towards what breaks a sine: the decimals nearest a whole or a half number of quarter
     * turns, and those either side, where a result or its cofunction is near 0 or the quarter turns may be
     * either, the two worst among them; either side of halfway between two of the tables' steps, where the rest
     * of the reduced angle is largest, and of pi/4; angles either side of 10^-5; the top of the range; and any
     * angle. */
    private static TwoIntDecimal NextAngle(DecimalGenerator generator)
    {
        int Choice = generator.Next(0, 100);
        int Sign = (generator.Next(0, 2) == 0) ? 1 : -1;
        if (Choice < 30)
        {
            int Turns = generator.Next(0, 10) switch
            {
                0 => WORST_QUARTER_TURNS[generator.Next(0, WORST_QUARTER_TURNS.Length)],
                1 or 2 => generator.Next(1, 100),
                3 or 4 => generator.Next(1, 100_000),
                5 or 6 => generator.Next(1, 10_000_000),
                _ => generator.Next(1, MOST_QUARTER_TURNS)
            };
            BigInteger HalfPi = HighPrecision.PI / 2;
            BigInteger Angle = (Turns * HalfPi)
                + ((generator.Next(0, 4) == 0) ? (HalfPi / 2) : BigInteger.Zero);
            TwoIntDecimal Nearest = NearestDecimal(Angle);
            return TwoIntDecimal.FromComponents(Sign * (Nearest.Mantissa + generator.Next(-1, 2)),
                Nearest.Exponent);
        }
        if (Choice < 45)
        {
            int Units = (generator.Next(0, 3) == 0) ? QUARTER_PI_UNITS
                : (generator.Next(0, DecimalTables.SINES.Count) * DecimalTables.TRIGONOMETRY_STEP)
                    + (DecimalTables.TRIGONOMETRY_STEP / 2);
            return TwoIntDecimal.FromComponents(Sign * (Units + generator.Next(-20, 21)), -1);
        }
        int Exponent = Choice switch
        {
            < 55 => generator.Next(-8, -3),
            < 62 => TwoIntDecimal.MANTISSA_EXPONENT,
            < 70 => generator.Next(-12, 9),
            _ => generator.Next(-5, 9)
        };
        return TwoIntDecimal.FromComponents(Sign * Math.Abs(generator.NextMantissa()), Exponent);
    }

    /* Ratios weighted towards what breaks an arc tangent: either side of halfway between two of the table's
     * tenths, where u is largest, and of a tenth, where the step changes; just below 1; tiny and huge; and any
     * ratio near 1 in size. */
    private static TwoIntDecimal NextArcRatio(DecimalGenerator generator)
    {
        int Choice = generator.Next(0, 100);
        int Sign = (generator.Next(0, 2) == 0) ? 1 : -1;
        if (Choice < 35)
        {
            int Units = (Choice < 25)
                ? (generator.Next(0, DecimalTables.ARCTANGENT_STEPS) * TENTH_UNITS) + (TENTH_UNITS / 2)
                : generator.Next(1, DecimalTables.ARCTANGENT_STEPS + 1) * TENTH_UNITS;
            return TwoIntDecimal.FromComponents(Sign * (Units + generator.Next(-2_000, 2_001)), -1);
        }
        if (Choice < 45)
        {
            return TwoIntDecimal.FromComponents(Sign * (TwoIntDecimal.MANTISSA_LIMIT
                - generator.Next(1, NEAR_ONE_UNITS)), -1);
        }
        int Exponent = Choice switch
        {
            < 55 => generator.Next(-12, -3),
            < 65 => generator.Next(2, 30),
            _ => generator.Next(-3, 3)
        };
        return TwoIntDecimal.FromComponents(Sign * Math.Abs(generator.NextMantissa()), Exponent);
    }

    /* Points for Atan2: a ratio as NextArcRatio weights them, or its reciprocal, times any x of either sign; y
     * equal to x or opposite; and both of any decades, now and then far apart. */
    private static (TwoIntDecimal Y, TwoIntDecimal X) NextArcPoint(DecimalGenerator generator)
    {
        TwoIntDecimal X = TwoIntDecimal.FromComponents(generator.NextMantissa(), generator.Next(-20, 21));
        int Choice = generator.Next(0, 100);
        if (Choice < 60)
        {
            TwoIntDecimal Ratio = NextArcRatio(generator);
            return (((generator.Next(0, 2) == 0) ? (TwoIntDecimal.One / Ratio) : Ratio) * X, X);
        }
        if (Choice < 70)
        {
            return ((generator.Next(0, 2) == 0) ? X : -X, X);
        }
        int Exponent = (Choice < 80) ? (X.Exponent + generator.Next(-60, 61)) : generator.Next(-20, 21);
        return (TwoIntDecimal.FromComponents(generator.NextMantissa(), Exponent), X);
    }

    /* Values for Asin and Acos: any of the decade below 1, just below 1 in size, of any decade below that; near
     * the sines and cosines of the angles whose tangents are the table's tenths and halfway between them, where
     * u is 0 or largest, and near sqrt(1/2), where the operands swap; and now and then -1, 0, 1 or a value past
     * them. */
    private static TwoIntDecimal NextArcSine(DecimalGenerator generator)
    {
        int Choice = generator.Next(0, 100);
        int Sign = (generator.Next(0, 2) == 0) ? 1 : -1;
        if (Choice < 15)
        {
            return TwoIntDecimal.FromComponents(Sign * Math.Abs(generator.NextMantissa()), -1);
        }
        if (Choice < 30)
        {
            int Below = generator.Next(1,
                (int)Math.Pow(10, generator.Next(1, TwoIntDecimal.MANTISSA_DIGIT_COUNT)));
            return TwoIntDecimal.FromComponents(Sign * (TwoIntDecimal.MANTISSA_LIMIT - Below), -1);
        }
        if (Choice < 40)
        {
            return TwoIntDecimal.FromComponents(Sign * Math.Abs(generator.NextMantissa()),
                generator.Next(-12, -1));
        }
        if (Choice < 70)
        {
            double Tangent = generator.Next(0, (2 * DecimalTables.ARCTANGENT_STEPS) + 1)
                / (2.0 * DecimalTables.ARCTANGENT_STEPS);
            double Value = ((generator.Next(0, 2) == 0) ? Tangent : 1) / Math.Sqrt(1 + (Tangent * Tangent));
            int Units = (int)Math.Round(Value * TwoIntDecimal.MANTISSA_LIMIT) + generator.Next(-500, 501);
            return TwoIntDecimal.FromComponents(Sign * Units, -1);
        }
        if (Choice < 75)
        {
            return TwoIntDecimal.FromComponents(Sign * (HALF_ROOT_TWO_UNITS + generator.Next(-1_000, 1_001)),
                -1);
        }
        if (Choice < 78)
        {
            TwoIntDecimal[] Edges = { TwoIntDecimal.One, -TwoIntDecimal.One, TwoIntDecimal.Zero,
                TwoIntDecimal.FromComponents(100_000_001, 0), TwoIntDecimal.FromComponents(-150_000_000, 0) };
            return Edges[generator.Next(0, Edges.Length)];
        }
        return TwoIntDecimal.FromComponents(Sign * Math.Abs(generator.NextMantissa()), generator.Next(-5, 0));
    }

    /* Values weighted towards what breaks a hyperbolic function: either side of halfway between two of the
     * tables' steps, where h is largest, and of a step; any from 0.05 to 0.075; either side of (k + 1/2) ln 10,
     * where the ln 10s taken off change; tiny ones either side of 10^-5; Tanh's saturation, from 10.5 to 13.5;
     * near the largest finite result; large ones; and any from 10^-4 to 100. */
    private static TwoIntDecimal NextHyperbolic(DecimalGenerator generator)
    {
        int Choice = generator.Next(0, 100);
        int Sign = (generator.Next(0, 2) == 0) ? 1 : -1;
        if (Choice < 25)
        {
            int Units = (generator.Next(0, 105) * HYPERBOLIC_STEP_UNITS)
                + ((Choice < 17) ? (HYPERBOLIC_STEP_UNITS / 2) : 0) + generator.Next(-3_000, 3_001);
            return TwoIntDecimal.FromComponents(Sign * Math.Max(Units, 1), 0);
        }
        if (Choice < 35)
        {
            return TwoIntDecimal.FromComponents(Sign * (NEAR_FIRST_STEP_START
                + generator.Next(0, NEAR_FIRST_STEP_SPAN + 1)), NEAR_FIRST_STEP_EXPONENT);
        }
        double Magnitude = Choice switch
        {
            < 43 => ((generator.Next(1, 8) + 0.5) * LN_10) + (generator.Next(-1_000, 1_001) * 1e-6),
            < 53 => (generator.Next(105_000, 135_001) * 1e-4),
            < 57 => 2.3025850e9 + generator.Next(0, 3_000),
            _ => 0
        };
        if (Magnitude > 0)
        {
            int Exponent = (int)Math.Floor(Math.Log10(Magnitude));
            return TwoIntDecimal.FromComponents(Sign * (int)Math.Round(Magnitude / Math.Pow(10, Exponent - 8)),
                Exponent);
        }
        int ValueExponent = Choice switch
        {
            < 66 => generator.Next(-12, -3),
            < 75 => generator.Next(1, 10),
            _ => generator.Next(-4, 2)
        };
        return TwoIntDecimal.FromComponents(Sign * Math.Abs(generator.NextMantissa()), ValueExponent);
    }

    /* Random checks. */
    private static FailedTestResult? CheckRandomSums(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            (TwoIntDecimal Left, TwoIntDecimal Right) = NextAddends(generator);
            Expect(Mismatches, () => $"{Describe(Left)} + {Describe(Right)}", () => Left + Right,
                ExactDecimal.Add(Parts(Left), Parts(Right)));
            Expect(Mismatches, () => $"{Describe(Left)} - {Describe(Right)}", () => Left - Right,
                ExactDecimal.Subtract(Parts(Left), Parts(Right)));
        }
        return CreateResult("random sums and differences, correctly rounded", Mismatches);
    }

    private static FailedTestResult? CheckRandomProducts(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            TwoIntDecimal Left = generator.NextDecimal();
            TwoIntDecimal Right = generator.NextDecimal();
            Expect(Mismatches, () => $"{Describe(Left)} * {Describe(Right)}", () => Left * Right,
                ExactDecimal.Multiply(Parts(Left), Parts(Right)));
        }
        return CreateResult("random products, correctly rounded", Mismatches);
    }

    /* Some divisors go into the numerator a whole number of times, or nearly. */
    private static FailedTestResult? CheckRandomQuotients(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            TwoIntDecimal Left = generator.NextDecimal();
            TwoIntDecimal Right = generator.NextDecimal();
            if ((generator.Next(0, 8) == 0) && TwoIntDecimal.IsFinite(Left) && !TwoIntDecimal.IsZero(Left))
            {
                long Mantissa = ((long)Left.Mantissa / generator.Next(1, 10)) + generator.Next(-2, 3);
                if (Math.Abs(Mantissa) >= TwoIntDecimal.MIN_MANTISSA)
                {
                    Right = TwoIntDecimal.FromComponents((int)Mantissa, generator.Next(-5, 6));
                }
            }
            Expect(Mismatches, () => $"{Describe(Left)} / {Describe(Right)}", () => Left / Right,
                ExactDecimal.Divide(Parts(Left), Parts(Right)));
        }
        return CreateResult("random quotients, correctly rounded", Mismatches);
    }

    /* Squares and the integers either side of them, and mantissas at the top of the range, whose roots round up
     * to the next decade, among random values. */
    private static FailedTestResult? CheckRandomSquareRoots(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            TwoIntDecimal Value = generator.NextDecimal();
            int Choice = generator.Next(0, 20);
            if (Choice < 3)
            {
                long Root = generator.Next(10_000, 31_623);
                TwoIntDecimal Square = TwoIntDecimal.FromComponents(
                    (int)((Root * Root) + generator.Next(-1, 2)), TwoIntDecimal.MANTISSA_EXPONENT);
                Value = TwoIntDecimal.FromComponents(Math.Abs(Square.Mantissa),
                    Square.Exponent + (2 * generator.Next(-5, 6)));
            }
            else if (Choice < 4)
            {
                Value = TwoIntDecimal.FromComponents(
                    generator.Next(999_999_000, TwoIntDecimal.MAX_MANTISSA + 1), generator.Next(-5, 6));
            }
            Expect(Mismatches, () => $"the square root of {Describe(Value)}",
                () => TwoIntDecimalMath.Sqrt(Value), ExactDecimal.SquareRoot(Parts(Value)));
        }
        return CreateResult("random square roots, correctly rounded", Mismatches);
    }

    /* Cubes of numbers of one to three digits and the integers either side of them, of either sign, and
     * mantissas at the top of the range, whose roots may round up to the next decade, among random values. */
    private static FailedTestResult? CheckRandomCubeRoots(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Value = generator.NextDecimal();
            int Choice = generator.Next(0, 20);
            if (Choice < 4)
            {
                long Root = generator.Next(1, 1_000);
                TwoIntDecimal Cube = TwoIntDecimal.FromComponents(
                    (int)((Root * Root * Root) + generator.Next(-1, 2)), TwoIntDecimal.MANTISSA_EXPONENT);
                int Sign = (generator.Next(0, 2) == 0) ? 1 : -1;
                Value = TwoIntDecimal.FromComponents(Sign * Cube.Mantissa,
                    Cube.Exponent + (3 * generator.Next(-5, 6)));
            }
            else if (Choice < 5)
            {
                Value = TwoIntDecimal.FromComponents(TwoIntDecimal.MAX_MANTISSA - generator.Next(0, 3),
                    (3 * generator.Next(-5, 6)) + 2);
            }
            ExpectFaithful(Mismatches, () => $"the cube root of {Describe(Value)}",
                () => TwoIntDecimalMath.Cbrt(Value), FaithfulDecimal.Cbrt(Parts(Value)), MAX_CUBE_ROOT_ERROR);
        }
        return CreateResult("random cube roots, within 0.5001 units in the last place", Mismatches);
    }

    /* Roots of values as the logarithms take them, and of values with exact roots, either of either sign, by
     * degrees of either sign, each through the program and through NthRoot, which gives the degrees 2, 3 and -1
     * to Sqrt, Cbrt and the reciprocal. */
    private static FailedTestResult? CheckRandomRoots(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Value = NextLogarithmArgument(generator);
            int Degree = NextRootDegree(generator);
            if (generator.Next(0, 5) == 0)
            {
                (Value, Degree) = NextExactRoot(generator);
            }
            if (generator.Next(0, 4) == 0)
            {
                Value = -Value;
            }
            FaithfulRange Expected = FaithfulDecimal.RootN(Parts(Value), Degree);
            ExpectFaithful(Mismatches, () => $"the root of degree {Degree} of {Describe(Value)}",
                () => TwoIntDecimalPrograms.RootN(Value, Degree), Expected, MAX_ROOT_ERROR);
            ExpectFaithful(Mismatches, () => $"NthRoot({Describe(Value)}, {Degree})",
                () => TwoIntDecimalMath.NthRoot(Value, Degree), Expected, MAX_ROOT_ERROR);
        }
        return CreateResult($"random roots, within {MAX_ROOT_ERROR} units in the last place", Mismatches);
    }

    private static FailedTestResult? CheckRandomPowers(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            (TwoIntDecimal Value, TwoIntDecimal Power) = NextPowArgument(generator);
            ExpectFaithful(Mismatches, () => $"{Describe(Value)} to the power of {Describe(Power)}",
                () => TwoIntDecimalMath.Pow(Value, Power), FaithfulDecimal.Pow(Parts(Value), Parts(Power)),
                MAX_POWER_ERROR);
        }
        return CreateResult($"random powers, within {MAX_POWER_ERROR} units in the last place", Mismatches);
    }

    /* Values within a few units of their last digit of 1, either side, to powers which take z close to either
     * end of the range: there the logarithm is all its last digits, and its ten digits past the fraction's
     * twenty-seventh place decide the result's last one, which the random powers rarely reach. */
    private static FailedTestResult? CheckPowersNearOne(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < NEAR_ONE_POWER_COUNT; Index++)
        {
            int Offset = generator.Next(1, NEAR_ONE_POWER_OFFSET + 1);
            TwoIntDecimal Value = (generator.Next(0, 2) == 0)
                ? TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA + Offset, 0)
                : TwoIntDecimal.FromComponents(TwoIntDecimal.MANTISSA_LIMIT - Offset, -1);
            TwoIntDecimal Target = POWER_RANGE - TwoIntDecimal.FromComponents(
                Math.Abs(generator.NextMantissa()), generator.Next(0, 8));
            TwoIntDecimal Power = Target / TwoIntDecimal.Abs(TwoIntDecimalMath.Log10(Value));
            Power = (generator.Next(0, 2) == 0) ? Power : -Power;
            ExpectFaithful(Mismatches, () => $"{Describe(Value)} to the power of {Describe(Power)}",
                () => TwoIntDecimalMath.Pow(Value, Power), FaithfulDecimal.Pow(Parts(Value), Parts(Power)),
                MAX_POWER_ERROR);
        }
        return CreateResult("powers of values within 20 units of 1, near the ends of the range", Mismatches);
    }

    /* Ten and e to a power, within one unit in the last place, and exact at whole powers of ten. */
    private static FailedTestResult? CheckRandomExponentials(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Power = NextPower(generator, false);
            ExpectFaithful(Mismatches, () => $"10 to the power of {Describe(Power)}",
                () => TwoIntDecimalMath.Exp10(Power), FaithfulDecimal.Exp10(Parts(Power)),
                MAX_EXPONENTIAL_ERROR);
            TwoIntDecimal NaturalPower = NextPower(generator, true);
            ExpectFaithful(Mismatches, () => $"e to the power of {Describe(NaturalPower)}",
                () => TwoIntDecimalMath.Exp(NaturalPower), FaithfulDecimal.Exp(Parts(NaturalPower)),
                MAX_EXPONENTIAL_ERROR);
        }
        return CreateResult($"random powers of ten and of e, within {MAX_EXPONENTIAL_ERROR} units in the last "
            + "place", Mismatches);
    }

    /* Logarithms in base ten, e and two, within one unit in the last place, and exact at powers of ten in base
     * ten and of two in base two. */
    private static FailedTestResult? CheckRandomLogarithms(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Value = NextLogarithmArgument(generator);
            ExpectFaithful(Mismatches, () => $"log10 of {Describe(Value)}",
                () => TwoIntDecimalMath.Log10(Value), FaithfulDecimal.Log10(Parts(Value)), MAX_LOGARITHM_ERROR);
            ExpectFaithful(Mismatches, () => $"ln of {Describe(Value)}", () => TwoIntDecimalMath.Log(Value),
                FaithfulDecimal.Log(Parts(Value)), MAX_LOGARITHM_ERROR);
            ExpectFaithful(Mismatches, () => $"log2 of {Describe(Value)}", () => TwoIntDecimalMath.Log2(Value),
                FaithfulDecimal.Log2(Parts(Value)), MAX_LOGARITHM_ERROR);
        }
        return CreateResult("random logarithms in base ten, e and two, within "
            + $"{MAX_LOGARITHM_ERROR} units in the last place",
            Mismatches);
    }

    /* Log with a base, on pairs of the same values, within one unit in the last place. */
    private static FailedTestResult? CheckRandomLogarithmsWithBase(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Value = NextLogarithmArgument(generator);
            TwoIntDecimal Base = NextLogarithmArgument(generator);
            ExpectFaithful(Mismatches, () => $"the log of {Describe(Value)} in base {Describe(Base)}",
                () => TwoIntDecimalMath.Log(Value, Base),
                FaithfulDecimal.LogWithBase(Parts(Value), Parts(Base)), MAX_LOGARITHM_WITH_BASE_ERROR);
        }
        return CreateResult("random logarithms with a base, within "
            + $"{MAX_LOGARITHM_WITH_BASE_ERROR} units in the last place", Mismatches);
    }

    /* Log with a base where the value, the base or both lie within 10^-7 of 1, so that a logarithm has too few
     * digits in the program's lowest int and has its last ones worked out again from D, which the random pairs
     * reach only now and then. */
    private static FailedTestResult? CheckLogarithmsWithBaseNearOne(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < NEAR_ONE_PAIR_COUNT; Index++)
        {
            int Choice = generator.Next(0, 3);
            TwoIntDecimal Value = (Choice == 1) ? NextLogarithmArgument(generator) : NextNearOne(generator);
            TwoIntDecimal Base = (Choice == 0) ? NextLogarithmArgument(generator) : NextNearOne(generator);
            ExpectFaithful(Mismatches, () => $"the log of {Describe(Value)} in base {Describe(Base)}",
                () => TwoIntDecimalMath.Log(Value, Base),
                FaithfulDecimal.LogWithBase(Parts(Value), Parts(Base)), MAX_LOGARITHM_WITH_BASE_ERROR);
        }
        return CreateResult("logarithms with a base near 1, within "
            + $"{MAX_LOGARITHM_WITH_BASE_ERROR} units in the last place", Mismatches);
    }

    /* Log with a base where the value, the base or both lie near the logarithms' step at 0.95238. */
    private static FailedTestResult? CheckLogarithmsWithBaseNearStep(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < NEAR_STEP_PAIR_COUNT; Index++)
        {
            int Choice = generator.Next(0, 3);
            TwoIntDecimal Value = (Choice == 1) ? NextLogarithmArgument(generator) : NextNearStep(generator);
            TwoIntDecimal Base = (Choice == 0) ? NextLogarithmArgument(generator) : NextNearStep(generator);
            ExpectFaithful(Mismatches, () => $"the log of {Describe(Value)} in base {Describe(Base)}",
                () => TwoIntDecimalMath.Log(Value, Base),
                FaithfulDecimal.LogWithBase(Parts(Value), Parts(Base)), MAX_LOGARITHM_WITH_BASE_ERROR);
        }
        return CreateResult("logarithms with a base near 0.952, within "
            + $"{MAX_LOGARITHM_WITH_BASE_ERROR} units in the last place", Mismatches);
    }

    /* A value from 0.95 to 0.955. */
    private static TwoIntDecimal NextNearStep(DecimalGenerator generator) =>
        TwoIntDecimal.FromComponents(generator.Next(NEAR_STEP_START, NEAR_STEP_END + 1), -1);

    /* A value other than 1 within 10^-7 of it, above or below. */
    private static TwoIntDecimal NextNearOne(DecimalGenerator generator)
    {
        int Offset = generator.Next(1, 100);
        return (generator.Next(0, 2) == 0)
            ? TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA + Offset, 0)
            : TwoIntDecimal.FromComponents(TwoIntDecimal.MANTISSA_LIMIT - Offset, -1);
    }

    /* The sine, cosine and tangent of angles as NextAngle weights them, within one unit in the last place. */
    private static FailedTestResult? CheckRandomTrigonometry(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Angle = NextAngle(generator);
            ExpectFaithful(Mismatches, () => $"the sine of {Describe(Angle)}",
                () => TwoIntDecimalMath.Sin(Angle), FaithfulDecimal.Sin(Parts(Angle)), MAX_TRIGONOMETRIC_ERROR);
            ExpectFaithful(Mismatches, () => $"the cosine of {Describe(Angle)}",
                () => TwoIntDecimalMath.Cos(Angle), FaithfulDecimal.Cos(Parts(Angle)), MAX_TRIGONOMETRIC_ERROR);
            ExpectFaithful(Mismatches, () => $"the tangent of {Describe(Angle)}",
                () => TwoIntDecimalMath.Tan(Angle), FaithfulDecimal.Tan(Parts(Angle)), MAX_TRIGONOMETRIC_ERROR);
        }
        return CreateResult("random sines, cosines and tangents, within "
            + $"{MAX_TRIGONOMETRIC_ERROR} units in the last place",
            Mismatches);
    }

    /* Arc tangents of ratios and their reciprocals, angles of points, arc sines and arc cosines, as
     * NextArcRatio, NextArcPoint and NextArcSine weight them, within one unit in the last place. */
    private static FailedTestResult? CheckRandomArcs(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Ratio = NextArcRatio(generator);
            TwoIntDecimal Tangent = (generator.Next(0, 3) == 0) ? (TwoIntDecimal.One / Ratio) : Ratio;
            ExpectFaithful(Mismatches, () => $"the arc tangent of {Describe(Tangent)}",
                () => TwoIntDecimalMath.Atan(Tangent), FaithfulDecimal.Atan(Parts(Tangent)), MAX_ARC_ERROR);
            (TwoIntDecimal Y, TwoIntDecimal X) = NextArcPoint(generator);
            ExpectFaithful(Mismatches, () => $"the angle of the point ({Describe(X)}, {Describe(Y)})",
                () => TwoIntDecimalMath.Atan2(Y, X), FaithfulDecimal.Atan2(Parts(Y), Parts(X)), MAX_ARC_ERROR);
            TwoIntDecimal Sine = NextArcSine(generator);
            ExpectFaithful(Mismatches, () => $"the arc sine of {Describe(Sine)}",
                () => TwoIntDecimalMath.Asin(Sine), FaithfulDecimal.Asin(Parts(Sine)), MAX_ARC_ERROR);
            ExpectFaithful(Mismatches, () => $"the arc cosine of {Describe(Sine)}",
                () => TwoIntDecimalMath.Acos(Sine), FaithfulDecimal.Acos(Parts(Sine)), MAX_ARC_ERROR);
        }
        return CreateResult(
            $"random arc tangents, arc sines and arc cosines, within {MAX_ARC_ERROR} units in the last place",
            Mismatches);
    }

    /* Angles of points whose magnitudes lie two decades apart either side of t = 1/20, where the step changes,
     * either way round. */
    private static FailedTestResult? CheckArcStepBoundary()
    {
        List<string> Mismatches = new();
        for (int Large = TwoIntDecimal.MAX_MANTISSA; Large >= STEP_BOUNDARY_LARGE_END;
            Large -= STEP_BOUNDARY_LARGE_STRIDE)
        {
            for (int Small = STEP_BOUNDARY_SMALL_START; Small <= STEP_BOUNDARY_SMALL_END;
                Small += STEP_BOUNDARY_SMALL_STRIDE)
            {
                TwoIntDecimal Near = TwoIntDecimal.FromComponents(Large, 0);
                TwoIntDecimal Far = TwoIntDecimal.FromComponents(Small, STEP_BOUNDARY_DECADES);
                ExpectFaithful(Mismatches, () => $"the angle of the point ({Describe(Far)}, {Describe(Near)})",
                    () => TwoIntDecimalMath.Atan2(Near, Far), FaithfulDecimal.Atan2(Parts(Near), Parts(Far)),
                    MAX_ARC_ERROR);
                ExpectFaithful(Mismatches, () => $"the angle of the point ({Describe(Near)}, {Describe(Far)})",
                    () => TwoIntDecimalMath.Atan2(Far, Near), FaithfulDecimal.Atan2(Parts(Far), Parts(Near)),
                    MAX_ARC_ERROR);
            }
        }
        return CreateResult("angles of points two decades apart either side of a twentieth, within "
            + $"{MAX_ARC_ERROR} units in the last place", Mismatches);
    }

    /* Hyperbolic sines, cosines and tangents of values as NextHyperbolic weights them, within one unit in the
     * last place. */
    private static FailedTestResult? CheckRandomHyperbolic(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_APPROXIMATION_COUNT; Index++)
        {
            TwoIntDecimal Value = NextHyperbolic(generator);
            ExpectFaithful(Mismatches, () => $"sinh of {Describe(Value)}", () => TwoIntDecimalMath.Sinh(Value),
                FaithfulDecimal.Sinh(Parts(Value)), MAX_HYPERBOLIC_ERROR);
            ExpectFaithful(Mismatches, () => $"cosh of {Describe(Value)}", () => TwoIntDecimalMath.Cosh(Value),
                FaithfulDecimal.Cosh(Parts(Value)), MAX_HYPERBOLIC_ERROR);
            ExpectFaithful(Mismatches, () => $"tanh of {Describe(Value)}", () => TwoIntDecimalMath.Tanh(Value),
                FaithfulDecimal.Tanh(Parts(Value)), MAX_HYPERBOLIC_ERROR);
        }
        return CreateResult("random hyperbolic sines, cosines and tangents, within "
            + $"{MAX_HYPERBOLIC_ERROR} units in the last place",
            Mismatches);
    }

    /* Values with a few digits after the point, exact halves and whole numbers give or take one unit, among
     * random values, in every mode. */
    private static FailedTestResult? CheckRandomRounding(DecimalGenerator generator)
    {
        (string Name, DecimalRoundingMode Mode, Func<TwoIntDecimal, TwoIntDecimal> Operation)[] Modes =
            new (string, DecimalRoundingMode, Func<TwoIntDecimal, TwoIntDecimal>)[]
        {
            ("Truncate", DecimalRoundingMode.TowardsZero, TwoIntDecimal.Truncate),
            ("Floor", DecimalRoundingMode.Down, TwoIntDecimal.Floor),
            ("Ceil", DecimalRoundingMode.Up, TwoIntDecimal.Ceil),
            ("Round", DecimalRoundingMode.HalfAwayFromZero, TwoIntDecimal.Round)
        };
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            TwoIntDecimal Value = (generator.Next(0, 2) == 0)
                ? TwoIntDecimal.FromComponents(generator.NextMantissa(), generator.Next(-4, 11))
                : generator.NextDecimal();
            if (generator.Next(0, 8) == 0)
            {
                int Exponent = generator.Next(0, TwoIntDecimal.MANTISSA_EXPONENT);
                int Unit = DecimalBlocks.PowerOfTen(TwoIntDecimal.MANTISSA_EXPONENT - Exponent);
                int Magnitude = Math.Clamp((generator.Next(1, 9) * TwoIntDecimal.MIN_MANTISSA / Unit * Unit)
                    + (Unit / 2 * generator.Next(0, 3)) + generator.Next(-1, 2), TwoIntDecimal.MIN_MANTISSA,
                    TwoIntDecimal.MAX_MANTISSA);
                Value = TwoIntDecimal.FromComponents(WithRandomSign(generator, Magnitude), Exponent);
            }
            foreach ((string Name, DecimalRoundingMode Mode, Func<TwoIntDecimal, TwoIntDecimal> Operation)
                in Modes)
            {
                Expect(Mismatches, () => $"{Name}({Describe(Value)})", () => Operation(Value),
                    ExactDecimal.Round(Parts(Value), Mode));
            }
        }
        return CreateResult("random rounding to whole numbers, exact", Mismatches);
    }

    /* Numbers of decimals near the value's own exponent, at the ends of int and of the exponent range, and
     * anywhere, some on values at the top of the exponent range, where moving the point would leave it. */
    private static FailedTestResult? CheckRandomRoundingToDecimals(DecimalGenerator generator)
    {
        int[] EdgeDecimals = { 0, 1, -1, 8, 9, 10, 20, -20, int.MaxValue, int.MinValue,
            TwoIntDecimal.MAX_EXPONENT, TwoIntDecimal.MIN_EXPONENT, TwoIntDecimal.MAX_EXPONENT + 10,
            TwoIntDecimal.MIN_EXPONENT - 10 };
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            TwoIntDecimal Value = (generator.Next(0, 4) == 0)
                ? TwoIntDecimal.FromComponents(generator.NextMantissa(),
                    generator.Next(TwoIntDecimal.MAX_EXPONENT - 20, TwoIntDecimal.MAX_EXPONENT + 1))
                : generator.NextDecimal();
            int Choice = generator.Next(0, 4);
            int Decimals = Choice switch
            {
                0 => EdgeDecimals[generator.Next(0, EdgeDecimals.Length)],
                1 => generator.Next(-12, 13),
                2 => generator.Next(int.MinValue, int.MaxValue),
                _ => generator.Next(-20, 20) - (TwoIntDecimal.IsFinite(Value) ? Value.Exponent : 0)
            };
            Expect(Mismatches, () => $"Round({Describe(Value)}, {Decimals})",
                () => TwoIntDecimal.Round(Value, Decimals),
                ExactDecimal.RoundToDecimals(Parts(Value), Decimals));
        }
        return CreateResult("random rounding to decimals, exact", Mismatches);
    }

    /* FromComponents on any ints, int to decimal and back, scaling by any power of ten, and negation. */
    private static FailedTestResult? CheckRandomConversions(DecimalGenerator generator)
    {
        int[] EdgeInts = { 0, 1, -1, 9, 10, int.MaxValue, int.MinValue, int.MaxValue - 1, int.MinValue + 1,
            999_999_999, 1_000_000_000, 999_999_995, 999_999_994, -999_999_995, 1_999_999_995, 2_147_483_645,
            TwoIntDecimal.MAX_EXPONENT, TwoIntDecimal.MIN_EXPONENT, TwoIntDecimal.MAX_EXPONENT + 8,
            TwoIntDecimal.MAX_EXPONENT + 9, TwoIntDecimal.MIN_EXPONENT - 2, 1_000_000_010, -1_000_000_010 };
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            int Mantissa = NextAnyInt(generator, EdgeInts);
            int Exponent = NextAnyInt(generator, EdgeInts);
            if (generator.Next(0, 2) == 0)
            {
                Exponent = generator.NextExponent();
            }
            Expect(Mismatches, () => $"FromComponents({Mantissa}, {Exponent})",
                () => TwoIntDecimal.FromComponents(Mantissa, Exponent),
                ExactDecimal.Normalize(Mantissa, Exponent));
            Expect(Mismatches, () => $"the decimal of {Mantissa}", () => Mantissa,
                ExactDecimal.FromInt(Mantissa));

            TwoIntDecimal Value = (generator.Next(0, 2) == 0)
                ? TwoIntDecimal.FromComponents(generator.NextMantissa(), generator.Next(-3, 12))
                : generator.NextDecimal();
            ExpectInt(Mismatches, () => $"the int of {Describe(Value)}", () => (int)Value,
                ExactDecimal.ToInt(Parts(Value)));
            int Power = (generator.Next(0, 2) == 0) ? generator.Next(-30, 31) : NextAnyInt(generator, EdgeInts);
            Expect(Mismatches, () => $"{Describe(Value)} times 10 to the power of {Power}",
                () => TwoIntDecimal.ScaleByPowerOfTen(Value, Power), ExactDecimal.Scale(Parts(Value), Power));
            Expect(Mismatches, () => $"-{Describe(Value)}", () => -Value, ExactDecimal.Negate(Parts(Value)));
        }
        return CreateResult("random conversions, normalisation, scaling and negation, exact", Mismatches);
    }

    /* Any int, a small one, or an edge. */
    private static int NextAnyInt(DecimalGenerator generator, int[] edges)
    {
        int Choice = generator.Next(0, 3);
        if (Choice == 0)
        {
            return generator.Next(int.MinValue, int.MaxValue);
        }
        return (Choice == 1) ? generator.Next(-1000, 1000) : edges[generator.Next(0, edges.Length)];
    }

    /* Values compared with themselves, with others of an exponent within one, and with any others. */
    private static FailedTestResult? CheckRandomComparisons(DecimalGenerator generator)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            TwoIntDecimal Left = generator.NextDecimal();
            int Choice = generator.Next(0, 3);
            TwoIntDecimal Right = (Choice == 0) ? Left
                : ((Choice == 1) ? generator.NextNear(Left, 1) : generator.NextDecimal());
            ExpectOrdering(Mismatches, Left, Right);
            int? Order = ExactDecimal.Compare(Parts(Left), Parts(Right));
            if (Order != null)
            {
                ExpectInt(Mismatches, () => $"Compare({Describe(Left)}, {Describe(Right)})",
                    () => TwoIntDecimal.Compare(Left, Right), Order.Value);
            }
        }
        return CreateResult("random comparisons, exact", Mismatches);
    }

    /* Every pair of special and extreme values, through every operation. */
    private static FailedTestResult? CheckSpecialValues()
    {
        TwoIntDecimal[] Values = new TwoIntDecimal[]
        {
            TwoIntDecimal.NaN, TwoIntDecimal.PositiveInfinity, TwoIntDecimal.NegativeInfinity,
            TwoIntDecimal.Zero, TwoIntDecimal.One, TwoIntDecimal.FromComponents(-TwoIntDecimal.MIN_MANTISSA, 0),
            TwoIntDecimal.MaxValue, TwoIntDecimal.MinValue, TwoIntDecimal.Epsilon,
            TwoIntDecimal.FromComponents(-TwoIntDecimal.MIN_MANTISSA, TwoIntDecimal.MIN_EXPONENT),
            TwoIntDecimal.FromComponents(TwoIntDecimal.MAX_MANTISSA, TwoIntDecimal.MIN_EXPONENT),
            TwoIntDecimal.FromComponents(TwoIntDecimal.MIN_MANTISSA, TwoIntDecimal.MAX_EXPONENT),
            TwoIntDecimal.Half, TwoIntDecimal.Pi
        };
        int[] Powers = { 0, 1, -1, TwoIntDecimal.MAX_EXPONENT, TwoIntDecimal.MIN_EXPONENT, int.MaxValue,
            int.MinValue };
        int[] Degrees = { 0, 1, -1, 2, -2, 3, -3, 4, 5, -5, LARGE_ROOT_DEGREE, -(LARGE_ROOT_DEGREE + 1),
            int.MaxValue, int.MinValue };
        List<string> Mismatches = new();
        foreach (TwoIntDecimal Left in Values)
        {
            foreach (TwoIntDecimal Right in Values)
            {
                Expect(Mismatches, () => $"{Describe(Left)} + {Describe(Right)}", () => Left + Right,
                    ExactDecimal.Add(Parts(Left), Parts(Right)));
                Expect(Mismatches, () => $"{Describe(Left)} - {Describe(Right)}", () => Left - Right,
                    ExactDecimal.Subtract(Parts(Left), Parts(Right)));
                Expect(Mismatches, () => $"{Describe(Left)} * {Describe(Right)}", () => Left * Right,
                    ExactDecimal.Multiply(Parts(Left), Parts(Right)));
                Expect(Mismatches, () => $"{Describe(Left)} / {Describe(Right)}", () => Left / Right,
                    ExactDecimal.Divide(Parts(Left), Parts(Right)));
                Expect(Mismatches, () => $"{Describe(Left)} % {Describe(Right)}", () => Left % Right,
                    ExactDecimal.Remainder(Parts(Left), Parts(Right)));
                ExpectOrdering(Mismatches, Left, Right);
                ExpectFaithful(Mismatches, () => $"the log of {Describe(Left)} in base {Describe(Right)}",
                    () => TwoIntDecimalMath.Log(Left, Right),
                    FaithfulDecimal.LogWithBase(Parts(Left), Parts(Right)), MAX_LOGARITHM_WITH_BASE_ERROR);
                ExpectFaithful(Mismatches, () => $"{Describe(Left)} to the power of {Describe(Right)}",
                    () => TwoIntDecimalMath.Pow(Left, Right), FaithfulDecimal.Pow(Parts(Left), Parts(Right)),
                    MAX_POWER_ERROR);
                ExpectFaithful(Mismatches,
                    () => $"the angle of the point ({Describe(Right)}, {Describe(Left)})",
                    () => TwoIntDecimalMath.Atan2(Left, Right),
                    FaithfulDecimal.Atan2(Parts(Left), Parts(Right)), MAX_ARC_ERROR);
            }

            Expect(Mismatches, () => $"-{Describe(Left)}", () => -Left, ExactDecimal.Negate(Parts(Left)));
            Expect(Mismatches, () => $"the square root of {Describe(Left)}", () => TwoIntDecimalMath.Sqrt(Left),
                ExactDecimal.SquareRoot(Parts(Left)));
            ExpectFaithful(Mismatches, () => $"the cube root of {Describe(Left)}",
                () => TwoIntDecimalMath.Cbrt(Left), FaithfulDecimal.Cbrt(Parts(Left)), MAX_CUBE_ROOT_ERROR);
            ExpectFaithful(Mismatches, () => $"10 to the power of {Describe(Left)}",
                () => TwoIntDecimalMath.Exp10(Left), FaithfulDecimal.Exp10(Parts(Left)), MAX_EXPONENTIAL_ERROR);
            ExpectFaithful(Mismatches, () => $"e to the power of {Describe(Left)}",
                () => TwoIntDecimalMath.Exp(Left), FaithfulDecimal.Exp(Parts(Left)), MAX_EXPONENTIAL_ERROR);
            ExpectFaithful(Mismatches, () => $"log10 of {Describe(Left)}", () => TwoIntDecimalMath.Log10(Left),
                FaithfulDecimal.Log10(Parts(Left)), MAX_LOGARITHM_ERROR);
            ExpectFaithful(Mismatches, () => $"ln of {Describe(Left)}", () => TwoIntDecimalMath.Log(Left),
                FaithfulDecimal.Log(Parts(Left)), MAX_LOGARITHM_ERROR);
            ExpectFaithful(Mismatches, () => $"log2 of {Describe(Left)}", () => TwoIntDecimalMath.Log2(Left),
                FaithfulDecimal.Log2(Parts(Left)), MAX_LOGARITHM_ERROR);
            ExpectFaithful(Mismatches, () => $"the sine of {Describe(Left)}", () => TwoIntDecimalMath.Sin(Left),
                FaithfulDecimal.Sin(Parts(Left)), MAX_TRIGONOMETRIC_ERROR);
            ExpectFaithful(Mismatches, () => $"the cosine of {Describe(Left)}",
                () => TwoIntDecimalMath.Cos(Left), FaithfulDecimal.Cos(Parts(Left)), MAX_TRIGONOMETRIC_ERROR);
            ExpectFaithful(Mismatches, () => $"the tangent of {Describe(Left)}",
                () => TwoIntDecimalMath.Tan(Left), FaithfulDecimal.Tan(Parts(Left)), MAX_TRIGONOMETRIC_ERROR);
            ExpectFaithful(Mismatches, () => $"the arc tangent of {Describe(Left)}",
                () => TwoIntDecimalMath.Atan(Left), FaithfulDecimal.Atan(Parts(Left)), MAX_ARC_ERROR);
            ExpectFaithful(Mismatches, () => $"the arc sine of {Describe(Left)}",
                () => TwoIntDecimalMath.Asin(Left), FaithfulDecimal.Asin(Parts(Left)), MAX_ARC_ERROR);
            ExpectFaithful(Mismatches, () => $"the arc cosine of {Describe(Left)}",
                () => TwoIntDecimalMath.Acos(Left), FaithfulDecimal.Acos(Parts(Left)), MAX_ARC_ERROR);
            ExpectFaithful(Mismatches, () => $"sinh of {Describe(Left)}", () => TwoIntDecimalMath.Sinh(Left),
                FaithfulDecimal.Sinh(Parts(Left)), MAX_HYPERBOLIC_ERROR);
            ExpectFaithful(Mismatches, () => $"cosh of {Describe(Left)}", () => TwoIntDecimalMath.Cosh(Left),
                FaithfulDecimal.Cosh(Parts(Left)), MAX_HYPERBOLIC_ERROR);
            ExpectFaithful(Mismatches, () => $"tanh of {Describe(Left)}", () => TwoIntDecimalMath.Tanh(Left),
                FaithfulDecimal.Tanh(Parts(Left)), MAX_HYPERBOLIC_ERROR);
            Expect(Mismatches, () => $"Floor({Describe(Left)})", () => TwoIntDecimal.Floor(Left),
                ExactDecimal.Round(Parts(Left), DecimalRoundingMode.Down));
            Expect(Mismatches, () => $"Ceil({Describe(Left)})", () => TwoIntDecimal.Ceil(Left),
                ExactDecimal.Round(Parts(Left), DecimalRoundingMode.Up));
            ExpectInt(Mismatches, () => $"the int of {Describe(Left)}", () => (int)Left,
                ExactDecimal.ToInt(Parts(Left)));
            foreach (int Degree in Degrees)
            {
                FaithfulRange Root = FaithfulDecimal.RootN(Parts(Left), Degree);
                ExpectFaithful(Mismatches, () => $"the root of degree {Degree} of {Describe(Left)}",
                    () => TwoIntDecimalPrograms.RootN(Left, Degree), Root, MAX_ROOT_ERROR);
                ExpectFaithful(Mismatches, () => $"NthRoot({Describe(Left)}, {Degree})",
                    () => TwoIntDecimalMath.NthRoot(Left, Degree), Root, MAX_ROOT_ERROR);
            }
            foreach (int Power in Powers)
            {
                Expect(Mismatches, () => $"{Describe(Left)} times 10 to the power of {Power}",
                    () => TwoIntDecimal.ScaleByPowerOfTen(Left, Power), ExactDecimal.Scale(Parts(Left), Power));
                Expect(Mismatches, () => $"Round({Describe(Left)}, {Power})",
                    () => TwoIntDecimal.Round(Left, Power), ExactDecimal.RoundToDecimals(Parts(Left), Power));
            }
        }
        return CreateResult("special and extreme values through every operation", Mismatches);
    }

    /* A value worked out from text, compared with the value expected written as text. */
    private static FailedTestResult? CheckValue(string testName, Func<TwoIntDecimal> operation, string expected)
    {
        List<string> Mismatches = new();
        Expect(Mismatches, () => testName, operation, Parts(TwoIntDecimal.Parse(expected)));
        return CreateResult(testName, Mismatches);
    }

    /* How many commands each program takes, which the backend will write one for one; changing one is a choice
     * to make on purpose. The remainder's depend on the difference of exponents d. */
    private static FailedTestResult? CheckProgramSizes()
    {
        DecimalRegisters First = new("a");
        DecimalRegisters Second = new("b");
        DecimalRegisters Result = new("r");
        DecimalOperand A = First.ToOperand();
        DecimalOperand B = Second.ToOperand();
        (ProviderProgram Program, int CommandCount)[] Programs = new (ProviderProgram, int)[]
        {
            (DecimalArithmetic.AddProgram(A, B, Result, false), 7),
            (DecimalArithmetic.AddProgram(A, B, Result, true), 7),
            (DecimalArithmetic.MultiplyProgram(A, B, Result), 5),
            (DecimalArithmetic.DivideProgram(A, B, Result), 7),
            (DecimalArithmetic.NegateProgram(A, Result), 2),
            (DecimalSquareRoot.SquareRootProgram(A, Result), 6),
            (DecimalCubeRoot.CubeRootProgram(A, Result), 7),
            (DecimalPower.RootNProgram(A, B.Mantissa, Result), 25),
            (DecimalPower.PowProgram(A, B, Result), 38),
            (DecimalConversion.NormalizeProgram(A.Mantissa, A.Exponent, Result), 4),
            (DecimalConversion.FromIntProgram(A.Mantissa, Result), 4),
            (DecimalConversion.ScaleProgram(A, B.Mantissa, Result), 2),
            (DecimalRounding.RoundProgram(A, DecimalRoundingMode.TowardsZero, Result), 3),
            (DecimalRounding.RoundProgram(A, DecimalRoundingMode.Down, Result), 3),
            (DecimalRounding.RoundProgram(A, DecimalRoundingMode.Up, Result), 3),
            (DecimalRounding.RoundProgram(A, DecimalRoundingMode.HalfAwayFromZero, Result), 3),
            (DecimalRounding.RoundToDecimalsProgram(A, B.Mantissa, Result), 3),
            (DecimalExponential.Exp10Program(A, Result), 10),
            (DecimalExponential.ExpProgram(A, Result), 14),
            (DecimalLogarithm.Log10Program(A, Result), 13),
            (DecimalLogarithm.LogProgram(A, Result), 12),
            (DecimalLogarithm.Log2Program(A, Result), 14),
            (DecimalLogarithm.LogWithBaseProgram(A, B, Result), 33),
            (DecimalTrigonometry.SinProgram(A, Result), 18),
            (DecimalTrigonometry.CosProgram(A, Result), 18),
            (DecimalTrigonometry.TanProgram(A, Result), 29),
            (DecimalInverseTrigonometry.AtanProgram(A, Result), 21),
            (DecimalInverseTrigonometry.Atan2Program(A, B, Result), 21),
            (DecimalInverseTrigonometry.AsinProgram(A, Result), 30),
            (DecimalInverseTrigonometry.AcosProgram(A, Result), 30),
            (DecimalHyperbolic.SinhProgram(A, Result), 16),
            (DecimalHyperbolic.CoshProgram(A, Result), 16),
            (DecimalHyperbolic.TanhProgram(A, Result), 27)
        };
        List<string> Mismatches = new();
        foreach ((ProviderProgram Program, int CommandCount) in Programs)
        {
            if (Program.Steps.Count != CommandCount)
            {
                Mismatches.Add($"\"{Program.Name}\" has {Program.Steps.Count} commands, not {CommandCount}");
            }
        }

        ProviderProgram Remainder = DecimalRemainder.RemainderProgram(A, B, Result);
        (int Difference, int CommandCount)[] Runs =
        {
            (0, 11), (6, 15), (DecimalRemainder.SQUARING_THRESHOLD, 91), (1_999_999_998, 327)
        };
        foreach ((int Difference, int CommandCount) in Runs)
        {
            EvaluationContext Context = new();
            Context.Write(First.Mantissa, 314_159_265);
            Context.Write(First.Exponent, TwoIntDecimal.MIN_EXPONENT + Difference);
            Context.Write(Second.Mantissa, 271_828_183);
            Context.Write(Second.Exponent, TwoIntDecimal.MIN_EXPONENT);
            try
            {
                Remainder.Run(Context);
            }
            catch (InvalidOperationException Failure)
            {
                Mismatches.Add($"the remainder {Difference} digits apart failed: {Failure.Message}");
                continue;
            }
            if (Context.CommandCount != CommandCount)
            {
                Mismatches.Add($"the remainder {Difference} digits apart took {Context.CommandCount} commands, "
                    + $"not {CommandCount}");
            }
        }
        return CreateResult("the commands each program takes", Mismatches);
    }

    /* That no two registers of a program share a name, since in game a register is its name, and that every
     * table a program looks up is one DecimalTables.ALL lists, whose files a datapack holds: every program
     * TwoIntDecimalPrograms runs, through every register its commands read or write, operands among them. */
    private static FailedTestResult? CheckRegisterNames()
    {
        List<string> Mismatches = new();
        FieldInfo[] Fields = typeof(TwoIntDecimalPrograms).GetFields(BindingFlags.NonPublic
            | BindingFlags.Static);
        foreach (ProviderProgram Program in Fields.Select(Field => Field.GetValue(null))
            .OfType<ProviderProgram>())
        {
            RecordingProviderNames Names = new();
            Names.Record(Program);
            foreach (IGrouping<string, Register> Group in Names.Registers.Values
                .GroupBy(Entry => Entry.DebugName))
            {
                if (Group.Count() > 1)
                {
                    Mismatches.Add($"\"{Group.Key}\" names {Group.Count()} registers of \"{Program.Name}\"");
                }
            }
            foreach (ProviderTable Table in Names.Tables.Where(Entry => !DecimalTables.ALL.Contains(Entry)))
            {
                Mismatches.Add($"\"{Program.Name}\" looks up \"{Table.DebugName}\", which DecimalTables.ALL "
                    + "leaves out");
            }
        }
        return CreateResult("every program's registers, no two of one named alike, and the tables it looks up",
            Mismatches);
    }

    /* Kept from before the rewrite on providers. */
    /* One remainder, with its operands and the value expected written as text. */
    private static FailedTestResult? CheckRemainder(string dividend, string divisor, string expected) =>
        CheckSameValue($"{dividend} % {divisor} is {expected}",
            () => TwoIntDecimal.Parse(dividend) % TwoIntDecimal.Parse(divisor), expected);

    /* Random operands whose exponents differ by minDifference to maxDifference, the dividend's minus the
     * divisor's, each remainder compared with the exact one. */
    private static FailedTestResult? CheckRandomRemainders(string testName, Random generator, int minDifference,
        int maxDifference)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_REMAINDER_COUNT; Index++)
        {
            int Difference = generator.Next(minDifference, maxDifference + 1);
            /* Both exponents have to stay in range, and only the side the difference moves towards can leave
             * it; working out the other side as well could overflow. */
            int LowestDivisorExponent = (Difference < 0) ? (TwoIntDecimal.MIN_EXPONENT - Difference)
                : TwoIntDecimal.MIN_EXPONENT;
            int HighestDivisorExponent = (Difference < 0) ? TwoIntDecimal.MAX_EXPONENT
                : (TwoIntDecimal.MAX_EXPONENT - Difference);
            int DivisorExponent = generator.Next(LowestDivisorExponent, HighestDivisorExponent + 1);
            TwoIntDecimal Dividend = CreateRandom(generator, DivisorExponent + Difference);
            TwoIntDecimal Divisor = CreateRandom(generator, DivisorExponent);
            Expect(Mismatches, () => $"{Describe(Dividend)} % {Describe(Divisor)}", () => Dividend % Divisor,
                ExactDecimal.Remainder(Parts(Dividend), Parts(Divisor)));
        }
        return CreateResult(testName, Mismatches);
    }

    /* Which values are odd integers, which is how Pow decides a negative base's sign. */
    private static FailedTestResult? CheckOddIntegers()
    {
        (string Value, bool IsOdd)[] Cases = new (string, bool)[]
        {
            ("3", true), ("-7", true), ("123456789", true), ("12", false), ("0", false),
            /* Ten digits, so a whole number of tens. */
            ("1234567890", false),
            ("2.5", false), ("0.5", false), ("NaN", false), ("Infinity", false)
        };

        List<string> Mismatches = new();
        foreach ((string Value, bool IsOdd) in Cases)
        {
            if (TwoIntDecimal.IsOddInteger(TwoIntDecimal.Parse(Value)) != IsOdd)
            {
                Mismatches.Add($"{Value} should {(IsOdd ? string.Empty : "not ")}be an odd integer");
            }
        }
        return CreateResult("which values are odd integers", Mismatches);
    }

    /* One power, with its operands and the value expected written as text. */
    private static FailedTestResult? CheckPow(string dec, string power, string expected) =>
        CheckSameValue($"{dec} to the power of {power} is {expected}",
            () => TwoIntDecimalMath.Pow(TwoIntDecimal.Parse(dec), TwoIntDecimal.Parse(power)), expected);

    /* One value multiplied by a power of ten, with the value and the result expected written as text. */
    private static FailedTestResult? CheckScale(string dec, int power, string expected) =>
        CheckSameValue($"{dec} times 10 to the power of {power} is {expected}",
            () => TwoIntDecimal.ScaleByPowerOfTen(TwoIntDecimal.Parse(dec), power), expected);

    /* A logarithm with a base, with the value, the base and the result expected written as text. */
    private static FailedTestResult? CheckLogWithBase(string value, string numberBase, string expected) =>
        CheckSameValue($"the log of {value} in base {numberBase} is {expected}",
            () => TwoIntDecimalMath.Log(TwoIntDecimal.Parse(value), TwoIntDecimal.Parse(numberBase)), expected);

    /* A sine, cosine or tangent, with the angle and the result expected written as text. */
    private static FailedTestResult? CheckTrigonometric(string function,
        Func<TwoIntDecimal, TwoIntDecimal> operation, string radians, string expected) =>
        CheckValue($"{function}({radians})", () => operation(TwoIntDecimal.Parse(radians)), expected);

    /* An arc tangent, arc sine or arc cosine, with the value and the result expected written as text. */
    private static FailedTestResult? CheckArc(string function, Func<TwoIntDecimal, TwoIntDecimal> operation,
        string value, string expected) =>
        CheckValue($"{function}({value})", () => operation(TwoIntDecimal.Parse(value)), expected);

    /* A hyperbolic sine, cosine or tangent, with the value and the result expected written as text. */
    private static FailedTestResult? CheckHyperbolic(string function,
        Func<TwoIntDecimal, TwoIntDecimal> operation, string value, string expected) =>
        CheckValue($"{function}({value})", () => operation(TwoIntDecimal.Parse(value)), expected);

    /* A function at the value, written as text, where its largest error was found, within its bound rather than
     * to a digit. */
    private static FailedTestResult? CheckWorstCase(string function,
        Func<TwoIntDecimal, TwoIntDecimal> operation, Func<(int, int), FaithfulRange> reference, string value,
        double maxError)
    {
        TwoIntDecimal Value = TwoIntDecimal.Parse(value);
        return CheckFaithful($"{function}({value}) within {maxError} units in the last place",
            () => operation(Value), () => reference(Parts(Value)), maxError);
    }

    /* The angle of a point, with y, x and the result expected written as text. */
    private static FailedTestResult? CheckAtan2(string y, string x, string expected) =>
        CheckValue($"Atan2({y}, {x})", () => TwoIntDecimalMath.Atan2(TwoIntDecimal.Parse(y),
            TwoIntDecimal.Parse(x)), expected);

    /* Ten to a power, with the power and the result expected written as text. */
    private static FailedTestResult? CheckExp10(string power, string expected) =>
        CheckSameValue($"10 to the power of {power} is {expected}",
            () => TwoIntDecimalMath.Exp10(TwoIntDecimal.Parse(power)), expected);

    /* A value worked out, against the value expected written as text, any NaN matching NaN; a program which
     * fails a command fails this case alone. */
    private static FailedTestResult? CheckSameValue(string testName, Func<TwoIntDecimal> operation,
        string expected)
    {
        try
        {
            TwoIntDecimal Actual = operation();
            return IsSameValue(Actual, TwoIntDecimal.Parse(expected)) ? null
                : new(testName, $"got {Actual} {Describe(Actual)}");
        }
        catch (InvalidOperationException Failure)
        {
            return new(testName, $"failed: {Failure.Message}");
        }
    }

    /* A function which approximates, within maxError units of the exact value rather than to a digit, where
     * the exact value lies too near halfway for a digit to be safe. */
    private static FailedTestResult? CheckFaithful(string testName, Func<TwoIntDecimal> operation,
        Func<FaithfulRange> expected, double maxError)
    {
        List<string> Mismatches = new();
        ExpectFaithful(Mismatches, () => testName, operation, expected(), maxError);
        return CreateResult(testName, Mismatches);
    }

    /* Helpers. */
    /* The decimal of nine digits nearest a value above 0 in HighPrecision's fixed point, halves up. */
    private static TwoIntDecimal NearestDecimal(BigInteger value)
    {
        int Digits = value.ToString().Length;
        BigInteger Unit = BigInteger.Pow(10, Digits - TwoIntDecimal.MANTISSA_DIGIT_COUNT);
        return TwoIntDecimal.FromComponents((int)((value + (Unit / 2)) / Unit),
            Digits - HighPrecision.DIGITS - 1);
    }

    /* A random value of nine significant digits and either sign, at the exponent given. */
    private static TwoIntDecimal CreateRandom(Random generator, int exponent)
    {
        int Magnitude = generator.Next(TwoIntDecimal.MIN_MANTISSA, TwoIntDecimal.MAX_MANTISSA + 1);
        return TwoIntDecimal.FromComponents((generator.Next(2) == 0) ? Magnitude : -Magnitude, exponent);
    }

    private static bool IsSameValue(TwoIntDecimal actual, TwoIntDecimal expected)
    {
        if (TwoIntDecimal.IsNaN(expected))
        {
            return TwoIntDecimal.IsNaN(actual);
        }
        return (actual.Mantissa == expected.Mantissa) && (actual.Exponent == expected.Exponent);
    }

    private static (int Mantissa, int Exponent) Parts(TwoIntDecimal dec) => (dec.Mantissa, dec.Exponent);

    /* A value's components, which reproduce it exactly, unlike its text. */
    private static string Describe(TwoIntDecimal dec) => $"({dec.Mantissa}, {dec.Exponent})";

    private static FailedTestResult? CreateResult(string testName, List<string> mismatches)
    {
        if (mismatches.Count == 0)
        {
            return null;
        }

        string Shown = string.Join(Environment.NewLine, mismatches.Take(MISMATCHES_SHOWN));
        string Rest = (mismatches.Count > MISMATCHES_SHOWN)
            ? $"{Environment.NewLine}and {mismatches.Count - MISMATCHES_SHOWN} more" : string.Empty;
        return new(testName, Shown + Rest);
    }


    // Inherited methods.
    public TestResults Test()
    {
        Random Generator = new(RANDOM_SEED);
        DecimalGenerator Decimals = new(RANDOM_SEED);
        FailedTestResult?[] Results = new FailedTestResult?[]
        {
            /* Every operation, against exact arithmetic. */
            CheckRandomSums(Decimals),
            CheckRandomProducts(Decimals),
            CheckRandomQuotients(Decimals),
            CheckRandomSquareRoots(Decimals),
            CheckRandomRounding(Decimals),
            CheckRandomRoundingToDecimals(Decimals),
            CheckRandomConversions(Decimals),
            CheckRandomComparisons(Decimals),
            CheckRandomCubeRoots(new DecimalGenerator(CUBE_ROOT_SEED)),
            CheckRandomRoots(new DecimalGenerator(ROOT_SEED)),
            CheckRandomPowers(new DecimalGenerator(POWER_SEED)),
            CheckPowersNearOne(new DecimalGenerator(POWER_SEED + 1)),
            CheckRandomExponentials(new DecimalGenerator(APPROXIMATION_SEED)),
            CheckRandomLogarithms(new DecimalGenerator(LOGARITHM_SEED)),
            CheckRandomLogarithmsWithBase(new DecimalGenerator(LOGARITHM_WITH_BASE_SEED)),
            CheckLogarithmsWithBaseNearOne(new DecimalGenerator(LOGARITHM_WITH_BASE_SEED + 1)),
            CheckLogarithmsWithBaseNearStep(new DecimalGenerator(LOGARITHM_WITH_BASE_SEED + 2)),
            CheckRandomTrigonometry(new DecimalGenerator(TRIGONOMETRY_SEED)),
            CheckRandomArcs(new DecimalGenerator(ARC_SEED)),
            CheckArcStepBoundary(),
            CheckRandomHyperbolic(new DecimalGenerator(HYPERBOLIC_SEED)),
            CheckSpecialValues(),
            CheckProgramSizes(),
            CheckRegisterNames(),
            /* Cancellation one exponent apart, which can drop up to nine decades below the larger operand. The
             * random sums can miss it, so these pin it as well. */
            CheckValue("1 - 0.999999999 is 1e-9",
                () => TwoIntDecimal.Parse("1") - TwoIntDecimal.Parse("0.999999999"), "1e-9"),
            CheckValue("1.00000001 - 0.999999999 is 1.1e-8",
                () => TwoIntDecimal.Parse("1.00000001") - TwoIntDecimal.Parse("0.999999999"), "1.1e-8"),
            CheckValue("-10 + 9.99999999 is -1e-8",
                () => TwoIntDecimal.Parse("-10") + TwoIntDecimal.Parse("9.99999999"), "-1e-8"),
            CheckValue("1.00012 - 0.999999999 is 0.000120001",
                () => TwoIntDecimal.Parse("1.00012") - TwoIntDecimal.Parse("0.999999999"), "0.000120001"),
            /* What the rewrite on providers fixed. Exponents ten apart, the larger operand exactly 1e8 and the
             * smaller above half its last digit drop a decade. */
            CheckValue("-10 + 5.32420268e-9 is -9.99999999",
                () => TwoIntDecimal.Parse("-10") + TwoIntDecimal.Parse("5.32420268e-9"), "-9.99999999"),
            /* Eight Newton steps settled a unit off. */
            CheckValue("the square root of 29.7365547 is 5.45312339",
                () => TwoIntDecimalMath.Sqrt(TwoIntDecimal.Parse("29.7365547")), "5.45312339"),
            /* And on a cube, three units off, as on 100 of 3,996 cubes of numbers of one to three digits. A
             * negative value has a negative root, and a root just below a power of ten rounds up to it. */
            CheckValue("the cube root of 166.375 is 5.5",
                () => TwoIntDecimalMath.Cbrt(TwoIntDecimal.Parse("166.375")), "5.5"),
            CheckValue("the cube root of -0.008 is -0.2",
                () => TwoIntDecimalMath.Cbrt(TwoIntDecimal.Parse("-0.008")), "-0.2"),
            CheckValue("the cube root of 999.999999 is 10",
                () => TwoIntDecimalMath.Cbrt(TwoIntDecimal.Parse("999.999999")), "10"),
            /* A root rounded once: the reciprocal of a square root, rounded twice, was five units off. An exact
             * root is exact, of a negative value too where the degree is odd, and so is a root at either end of
             * the range, where the degree is split. */
            CheckValue("the root of degree -2 of 1.00000001 is 0.999999995",
                () => TwoIntDecimalMath.NthRoot(TwoIntDecimal.Parse("1.00000001"), -2), "0.999999995"),
            CheckValue("the root of degree 4 of 16 is 2",
                () => TwoIntDecimalMath.NthRoot(TwoIntDecimal.Parse("16"), 4), "2"),
            CheckValue("the root of degree 5 of -0.00032 is -0.2",
                () => TwoIntDecimalMath.NthRoot(TwoIntDecimal.Parse("-0.00032"), 5), "-0.2"),
            CheckValue("the root of degree -8 of 1e8 is 0.1",
                () => TwoIntDecimalMath.NthRoot(TwoIntDecimal.Parse("1e8"), -8), "0.1"),
            CheckValue("the root of degree 999999999 of 1e999999999 is 10",
                () => TwoIntDecimalMath.NthRoot(TwoIntDecimal.Parse("1e999999999"), 999_999_999), "10"),
            CheckValue("the root of degree 1000000000 of 1e999999999 is 9.99999998",
                () => TwoIntDecimalMath.NthRoot(TwoIntDecimal.Parse("1e999999999"), 1_000_000_000),
                "9.99999998"),
            /* Moving the point first saturated. */
            CheckValue("Round(5.12345678e999999995, 5) keeps the value",
                () => TwoIntDecimal.Round(TwoIntDecimal.Parse("5.12345678e999999995"), 5),
                "5.12345678e999999995"),
            /* Nine or more decimals used to keep the value as it was. */
            CheckValue("Round(0.000572988269, 10) is 0.0005729883",
                () => TwoIntDecimal.Round(TwoIntDecimal.Parse("0.000572988269"), 10), "0.0005729883"),
            /* An exponent at either end of int used to wrap around. */
            CheckValue("FromComponents(-263, int.MinValue) is 0",
                () => TwoIntDecimal.FromComponents(-263, int.MinValue), "0"),
            CheckValue("FromComponents(int.MaxValue, int.MaxValue) is Infinity",
                () => TwoIntDecimal.FromComponents(int.MaxValue, int.MaxValue), "Infinity"),
            /* A logarithm near 0 keeps every digit, which the series of before did not, and one whose exact
             * value has nine digits is exact, at either end of the range too. */
            CheckValue("log10 of 0.999999999 is -4.34294482e-10",
                () => TwoIntDecimalMath.Log10(TwoIntDecimal.Parse("0.999999999")), "-4.34294482e-10"),
            CheckValue("ln of 1.00000001 is 9.99999995e-9",
                () => TwoIntDecimalMath.Log(TwoIntDecimal.Parse("1.00000001")), "9.99999995e-9"),
            CheckValue("log10 of 1e999999999 is 999999999",
                () => TwoIntDecimalMath.Log10(TwoIntDecimal.Parse("1e999999999")), "999999999"),
            CheckValue("log10 of 1e-999999999 is -999999999",
                () => TwoIntDecimalMath.Log10(TwoIntDecimal.Parse("1e-999999999")), "-999999999"),
            CheckValue("log2 of 536870912 is 29",
                () => TwoIntDecimalMath.Log2(TwoIntDecimal.Parse("536870912")), "29"),
            CheckValue("log2 of 0.000244140625 is -12",
                () => TwoIntDecimalMath.Log2(TwoIntDecimal.Parse("0.000244140625")), "-12"),
            CheckValue("ln of 1 is 0", () => TwoIntDecimalMath.Log(TwoIntDecimal.One), "0"),
            /* With a base, exact where the quotient has nine digits, which the quotient of two logarithms of
             * nine digits each missed, and its special values those Divide gives the two logarithms. */
            CheckLogWithBase("8", "2", "3"),
            CheckLogWithBase("0.001", "10", "-3"),
            CheckLogWithBase("10", "100", "0.5"),
            CheckLogWithBase("123.456789", "123.456789", "1"),
            CheckLogWithBase("1", "7", "0"),
            CheckLogWithBase("7", "1", "Infinity"),
            CheckLogWithBase("0.5", "1", "-Infinity"),
            CheckLogWithBase("1", "1", "NaN"),
            CheckLogWithBase("0", "2", "-Infinity"),
            CheckLogWithBase("2", "0", "0"),
            CheckLogWithBase("Infinity", "0.5", "-Infinity"),
            CheckLogWithBase("Infinity", "0", "NaN"),
            CheckLogWithBase("-2", "2", "NaN"),
            /* Near 0.952, either side of the logarithms' step from R = 10 to 11, where the logarithms are small
             * and the cube of u largest, which is why the cube is summed exactly. */
            CheckLogWithBase("0.953093", "0.951955254", "0.975740848"),
            CheckLogWithBase("0.953553256", "0.951738981", "0.961498437"),
            CheckLogWithBase("0.614922441", "0.952529512", "9.9982984"),

            /* The case language.md gave for the old remainder, whose quotient rounded up to 3. */
            CheckRemainder("8.99999999", "3", "2.99999999"),
            /* The sign is the dividend's, as in C#, and a remainder of zero has none. */
            CheckRemainder("7", "3", "1"),
            CheckRemainder("-7", "3", "-1"),
            CheckRemainder("7", "-3", "1"),
            CheckRemainder("-7", "-3", "-1"),
            CheckRemainder("-6", "3", "0"),
            CheckRemainder("5.5", "2", "1.5"),
            CheckRemainder("1", "0.3", "0.1"),
            CheckRemainder("2.5", "0.7", "0.4"),
            /* A dividend of a smaller exponent is smaller than the divisor, so it is its own remainder. */
            CheckRemainder("0.00001", "3", "0.00001"),
            /* Quotients far past nine digits, up to the widest difference of exponents. */
            CheckRemainder("1000000000", "7", "6"),
            CheckRemainder("1e20", "3", "1"),
            CheckRemainder("123456789", "1e-9", "0"),
            CheckRemainder("1e999999999", "7", "6"),
            CheckRemainder("-1e999999999", "7", "-6"),
            /* A remainder too small for the format flushes to zero, as any underflow does. */
            CheckRemainder("1.00000001e-999999999", "1e-999999999", "0"),
            /* The special values, as IEEE-754's remainder gives them. */
            CheckRemainder("5", "0", "NaN"),
            CheckRemainder("Infinity", "5", "NaN"),
            CheckRemainder("NaN", "5", "NaN"),
            CheckRemainder("5", "NaN", "NaN"),
            CheckRemainder("5", "Infinity", "5"),
            CheckRemainder("-5", "-Infinity", "-5"),
            CheckRemainder("0", "5", "0"),
            /* On both sides of where the remainder switches from steps of digits to squaring. */
            CheckRandomRemainders("random remainders, exponents differing by up to the squaring threshold",
                Generator, 0, DecimalRemainder.SQUARING_THRESHOLD),
            CheckRandomRemainders("random remainders, exponents differing by more than the squaring threshold",
                Generator, DecimalRemainder.SQUARING_THRESHOLD + 1, LONG_DIFFERENCE_LIMIT),
            CheckRandomRemainders("random remainders, exponents differing by up to the widest the format has",
                Generator, LONG_DIFFERENCE_LIMIT + 1, TwoIntDecimal.MAX_EXPONENT - TwoIntDecimal.MIN_EXPONENT),
            CheckRandomRemainders("random remainders, dividends of the smaller exponent", Generator,
                -LONG_DIFFERENCE_LIMIT, -1),
            CheckOddIntegers(),
            /* Squaring out rounded once a multiplication, and the logarithm of nine digits lost one digit of
             * the result for every power of ten in the power; a power through twenty digits of the logarithm is
             * exact where its result has nine digits, and keeps every digit to the ends of the range.
             * 1.00000001^100000000 lies 0.013 units from halfway, so it is held to the bound, not a digit. */
            CheckPow("2", "10", "1024"),
            CheckPow("4", "0.5", "2"),
            CheckPow("2", "-10", "0.0009765625"),
            CheckPow("-2", "-3", "-0.125"),
            CheckPow("3.14159265", "1", "3.14159265"),
            CheckPow("10", "999999999", "1e999999999"),
            CheckPow("10", "1000000000", "Infinity"),
            CheckPow("1.23456789", "10", "8.22526259"),
            CheckFaithful($"1.00000001 to the power of 100000000, within {MAX_POWER_ERROR} units in the last "
                + "place",
                () => TwoIntDecimalMath.Pow(TwoIntDecimal.Parse("1.00000001"), TwoIntDecimal.Parse("1e8")),
                () => FaithfulDecimal.Pow((100_000_001, 0), (100_000_000, 8)), MAX_POWER_ERROR),
            CheckPow("0.999999999", "1e18", "7.57880846e-434294483"),
            CheckPow("0.5", "1e9", "2.16779797e-301029996"),
            /* A negative base to an odd power keeps its sign when it overflows through a negative power, which
             * squaring out lost, as 1 / 0. */
            CheckPow("-1e-600000000", "-3", "-Infinity"),
            CheckPow("-2", "3", "-8"),
            CheckPow("-2", "4", "16"),
            CheckPow("-1", "999999999", "-1"),
            /* A power of a billion or more is a whole number of tens, so even, which "% 2" used to deny. */
            CheckPow("-1", "3333333330", "1"),
            CheckPow("-1.5", "9999999990", "Infinity"),
            /* A shift past the exponent's range saturates, however far past it is, int's own ends included. */
            CheckScale("1", 5, "100000"),
            CheckScale("1.5", TwoIntDecimal.MAX_EXPONENT, "1.5e999999999"),
            CheckScale("1.5", TwoIntDecimal.MAX_EXPONENT + 1, "Infinity"),
            CheckScale("1", int.MaxValue, "Infinity"),
            CheckScale("-1", int.MaxValue, "-Infinity"),
            CheckScale("9.99999999e999999999", 1, "Infinity"),
            CheckScale("1", TwoIntDecimal.MIN_EXPONENT, "1e-999999999"),
            CheckScale("1", TwoIntDecimal.MIN_EXPONENT - 1, "0"),
            CheckScale("1", int.MinValue, "0"),
            CheckScale("1e-999999999", -1, "0"),
            CheckExp10("2000000000", "Infinity"),
            CheckExp10("-2000000000", "0"),
            /* A result near 0 keeps every digit, however large the angle: below 10^-5 an angle is its own sine
             * and tangent, and the angles whose reduced angles lie nearest 0 keep all of them. Cos(534483448)
             * lies 0.04 units from halfway, which a reduction off by 4e-20 would turn. */
            CheckTrigonometric("Sin", TwoIntDecimalMath.Sin, "1e-12", "1e-12"),
            CheckTrigonometric("Cos", TwoIntDecimalMath.Cos, "1e-12", "1"),
            CheckTrigonometric("Tan", TwoIntDecimalMath.Tan, "1e-12", "1e-12"),
            CheckTrigonometric("Sin", TwoIntDecimalMath.Sin, "3.14159265", "3.58979324e-9"),
            CheckTrigonometric("Cos", TwoIntDecimalMath.Cos, "534483448", "-5.2231664e-10"),
            CheckTrigonometric("Tan", TwoIntDecimalMath.Tan, "534483448", "1.91454747e9"),
            CheckTrigonometric("Cos", TwoIntDecimalMath.Cos, "65740890.9", "-3.58134933e-10"),
            CheckTrigonometric("Tan", TwoIntDecimalMath.Tan, "65740890.9", "2.79224367e9"),
            CheckTrigonometric("Sin", TwoIntDecimalMath.Sin, "999999999", "-0.410137277"),
            CheckTrigonometric("Cos", TwoIntDecimalMath.Cos, "999999999", "0.912023801"),
            CheckTrigonometric("Tan", TwoIntDecimalMath.Tan, "0.785398163", "0.999999999"),
            CheckTrigonometric("Sin", TwoIntDecimalMath.Sin, "1e9", "NaN"),
            CheckTrigonometric("Tan", TwoIntDecimalMath.Tan, "-1e9", "NaN"),
            /* Terms below a few tenths of a unit, which the random angles rarely see: each of these turns where
             * the series' h^6 term, A h1^2/2's smallest partial product, A by h1 h2, or the sine's lowest int
             * in a quotient is left out. The last two lie 0.02 and 0.03 units from halfway, and their reduced
             * angles, 3.2e-9 and 2.3e-9, are kept exactly. */
            CheckTrigonometric("Sin", TwoIntDecimalMath.Sin, "0.0716198662", "0.071558654"),
            CheckTrigonometric("Sin", TwoIntDecimalMath.Sin, "37597685.6", "-0.0756712236"),
            CheckTrigonometric("Sin", TwoIntDecimalMath.Sin, "14978868.8", "0.0718488847"),
            CheckTrigonometric("Tan", TwoIntDecimalMath.Tan, "1.57079633", "-312002417"),
            CheckTrigonometric("Tan", TwoIntDecimalMath.Tan, "9690.24254", "-438066975"),
            /* The special values, each the nearest decimal: pi/2, pi/4 and 3pi/4 at the infinities, pi at 0 for
             * a negative x, and an arc tangent or arc sine its own value below 10^-5, and wherever a quotient
             * lies far enough below 1, which keeps every digit. */
            CheckArc("Atan", TwoIntDecimalMath.Atan, "-Infinity", "-1.57079633"),
            CheckArc("Atan", TwoIntDecimalMath.Atan, "1", "0.785398163"),
            CheckArc("Atan", TwoIntDecimalMath.Atan, "1e-12", "1e-12"),
            CheckAtan2("Infinity", "Infinity", "0.785398163"),
            CheckAtan2("-Infinity", "-Infinity", "-2.35619449"),
            CheckAtan2("Infinity", "-3", "1.57079633"),
            CheckAtan2("2", "-Infinity", "3.14159265"),
            CheckAtan2("0", "-1", "3.14159265"),
            CheckAtan2("0", "0", "0"),
            CheckAtan2("-5", "0", "-1.57079633"),
            CheckAtan2("1", "-1", "2.35619449"),
            CheckAtan2("1e-30", "3", "3.33333333e-31"),
            CheckAtan2("-3e-20", "4e20", "-7.5e-41"),
            CheckAtan2("-1e-30", "-1", "-3.14159265"),
            /* Two decades apart with t just below 1/20, where a float ratio of the mantissas rounds the step
             * up, and NaN against 200, which the arithmetic reads as such a pair. */
            CheckAtan2("0.999999999", "20", "0.0499583957"),
            CheckAtan2("20", "0.999999999", "1.52083793"),
            CheckAtan2("-0.999999999", "-20", "-3.09163426"),
            CheckAtan2("NaN", "200", "NaN"),
            CheckArc("Asin", TwoIntDecimalMath.Asin, "-1", "-1.57079633"),
            CheckArc("Asin", TwoIntDecimalMath.Asin, "0.5", "0.523598776"),
            CheckArc("Asin", TwoIntDecimalMath.Asin, "1e-12", "1e-12"),
            CheckArc("Asin", TwoIntDecimalMath.Asin, "1.00000001", "NaN"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "-1", "3.14159265"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "1", "0"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "-0.5", "2.0943951"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "1e-12", "1.57079633"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "-1.5", "NaN"),
            /* Near 1 an arc cosine is about sqrt(2 (1 - x)), and all its digits come from the root of 1 - x^2
             * and that root's share. */
            CheckArc("Acos", TwoIntDecimalMath.Acos, "0.99999999", "1.41421356e-4"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "0.9999999", "4.47213599e-4"),
            CheckArc("Asin", TwoIntDecimalMath.Asin, "0.9999999", "1.57034911"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "-0.99999999", "3.14145123"),
            /* A result from 1 on rounds at its tenth digit, which is 5 in atan(13) = 1.494024435525..., and in
             * 2.214297435588..., the angle of the point (-3, 4) and the arc cosine of -0.6. And a term of a few
             * hundredths of a unit, which the random values rarely see: Asin(0.0673032518), 0.026 units from
             * halfway, turns where the cosine's share leaves out the factor 1 - t_j u. */
            CheckArc("Atan", TwoIntDecimalMath.Atan, "13", "1.49402444"),
            CheckAtan2("4", "-3", "2.21429744"),
            CheckArc("Acos", TwoIntDecimalMath.Acos, "-0.6", "2.21429744"),
            CheckArc("Asin", TwoIntDecimalMath.Asin, "0.0673032518", "0.0673541666"),
            /* The special values: at 0 and below 10^-5 the value itself and 1, an infinity of the result's sign
             * past the largest finite result, which e^x / 2 passes between 2.30258509e9 and 2.30258510e9, and 1
             * of the value's sign for Tanh from 13 on; just below it Tanh is worked out, and rounds to 1. */
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "-1e-12", "-1e-12"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "1e-12", "1"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "1e-12", "1e-12"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "-Infinity", "-Infinity"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "-Infinity", "Infinity"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "Infinity", "1"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "-13", "-1"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "12.9999999", "1"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "-2302585090", "2.50422003e999999998"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "-2302585100", "-Infinity"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "2.31e9", "Infinity"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "1e10", "Infinity"),
            /* Values the reduction takes ln 10s off, and those either side of where it starts to, 1.5 ln 10 =
             * 3.45387764; and results near 0 and near 1, each keeping its digits. */
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "1", "1.17520119"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "-3.45", "-15.7343233"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "3.4538776", "15.7955763"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "3.45387764", "15.8271997"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "13", "221206.696"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "-13", "221206.696"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "100", "1.34405857e43"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "-700.5", "-8.36092981e303"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "700", "5.07116027e303"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "2302585090", "2.50422003e999999998"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "0.0000123456789", "0.0000123456789"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "0.0000123456789", "0.0000123456789"),
            CheckHyperbolic("Cosh", TwoIntDecimalMath.Cosh, "0.00001", "1"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "0.5", "0.462117157"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "-1", "-0.761594156"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "5", "0.999909204"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "10", "0.999999996"),
            CheckHyperbolic("Tanh", TwoIntDecimalMath.Tanh, "10.7", "0.999999999"),
            /* Terms of about a tenth of a unit, which the random values rarely see: Sinh(-0.0633770028), 0.2
             * units from halfway, turns where the series' h^6 term is left out, and Sinh(-0.0723016949), 0.085
             * units from halfway, where A h1 h2 is taken away rather than added. */
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "-0.0633770028", "-0.0634194385"),
            CheckHyperbolic("Sinh", TwoIntDecimalMath.Sinh, "-0.0723016949", "-0.0723647046"),
            /* The largest error found for each function, held to its bound rather than a digit. */
            CheckWorstCase("Exp10", TwoIntDecimalMath.Exp10, FaithfulDecimal.Exp10, "-0.000106381426",
                MAX_EXPONENTIAL_ERROR),
            CheckWorstCase("Exp", TwoIntDecimalMath.Exp, FaithfulDecimal.Exp, "-0.00101337057",
                MAX_EXPONENTIAL_ERROR),
            CheckWorstCase("Log", TwoIntDecimalMath.Log, FaithfulDecimal.Log, "0.952529512",
                MAX_LOGARITHM_ERROR),
            CheckWorstCase("Log2", TwoIntDecimalMath.Log2, FaithfulDecimal.Log2, "0.95401828",
                MAX_LOGARITHM_ERROR),
            CheckWorstCase("Sin", TwoIntDecimalMath.Sin, FaithfulDecimal.Sin, "0.0734162843",
                MAX_TRIGONOMETRIC_ERROR),
            CheckWorstCase("Cos", TwoIntDecimalMath.Cos, FaithfulDecimal.Cos, "73.8972045",
                MAX_TRIGONOMETRIC_ERROR),
            CheckWorstCase("Tan", TwoIntDecimalMath.Tan, FaithfulDecimal.Tan, "0.072637564",
                MAX_TRIGONOMETRIC_ERROR),
            CheckWorstCase("Atan", TwoIntDecimalMath.Atan, FaithfulDecimal.Atan, "0.0500675935", MAX_ARC_ERROR),
            CheckFaithful($"Atan2(0.0500675935, 1) within {MAX_ARC_ERROR} units in the last place",
                () => TwoIntDecimalMath.Atan2(TwoIntDecimal.Parse("0.0500675935"), TwoIntDecimal.One),
                () => FaithfulDecimal.Atan2((500_675_935, -2), (100_000_000, 0)), MAX_ARC_ERROR),
            CheckWorstCase("Asin", TwoIntDecimalMath.Asin, FaithfulDecimal.Asin, "0.0500110371", MAX_ARC_ERROR),
            CheckWorstCase("Acos", TwoIntDecimalMath.Acos, FaithfulDecimal.Acos, "0.998631504", MAX_ARC_ERROR),
            CheckWorstCase("Sinh", TwoIntDecimalMath.Sinh, FaithfulDecimal.Sinh, "0.0636426348",
                MAX_HYPERBOLIC_ERROR),
            CheckWorstCase("Cosh", TwoIntDecimalMath.Cosh, FaithfulDecimal.Cosh, "2.93750286",
                MAX_HYPERBOLIC_ERROR),
            CheckWorstCase("Tanh", TwoIntDecimalMath.Tanh, FaithfulDecimal.Tanh, "0.063375774",
                MAX_HYPERBOLIC_ERROR)
        };
        return new(Results.Length, Results.OfType<FailedTestResult>().ToArray());
    }
}
