using System.Numerics;
using KeigValCompiler.Semantician;

namespace KeigValCompilerTest;

/* Checks TwoIntDecimal, the specification of the runtime's decimal arithmetic, against exact arithmetic. So far
 * that is the remainder, which has to be exact, on chosen operands and on random ones compared with a remainder
 * worked out with BigInteger, across every difference of exponents the format allows; the sign Pow gives a
 * negative base, which follows whether the power is an odd integer; and that multiplying by a power of ten
 * saturates to an infinity or to zero however far out of range it goes. Random operands come from a fixed seed,
 * so that a failure repeats. The rest of the type is not tested yet. */
public class TwoIntDecimalTester : ICodeTester
{
    // Static fields.
    private const int RANDOM_SEED = 20261127;
    private const int RANDOM_CASE_COUNT = 5_000;
    /* TwoIntDecimal's limit on taking one digit of long division per power of ten, past which it squares; the
     * random operands are drawn on both sides of it. */
    private const int DIGIT_STEP_LIMIT = 64;
    private const int LONG_DIFFERENCE_LIMIT = 2_000;
    private const int MISMATCHES_SHOWN = 5;


    // Fields.
    public string Name => "TwoIntDecimal";


    // Private static methods.
    /* One remainder, with its operands and the value expected written as text. */
    private static FailedTestResult? CheckRemainder(string dividend, string divisor, string expected)
    {
        TwoIntDecimal Actual = TwoIntDecimal.Parse(dividend) % TwoIntDecimal.Parse(divisor);
        if (IsSameValue(Actual, TwoIntDecimal.Parse(expected)))
        {
            return null;
        }
        return new($"{dividend} % {divisor} is {expected}", $"got {Actual} {Describe(Actual)}");
    }

    /* Random operands whose exponents differ by minDifference to maxDifference, the dividend's minus the
     * divisor's, each remainder compared with the exact one. */
    private static FailedTestResult? CheckRandomRemainders(string testName, Random generator, int minDifference,
        int maxDifference)
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < RANDOM_CASE_COUNT; Index++)
        {
            int Difference = generator.Next(minDifference, maxDifference + 1);
            /* Both exponents have to stay in range, and only the side the difference moves towards can leave it;
             * working out the other side as well could overflow. */
            int LowestDivisorExponent = (Difference < 0) ? (TwoIntDecimal.MIN_EXPONENT - Difference)
                : TwoIntDecimal.MIN_EXPONENT;
            int HighestDivisorExponent = (Difference < 0) ? TwoIntDecimal.MAX_EXPONENT
                : (TwoIntDecimal.MAX_EXPONENT - Difference);
            int DivisorExponent = generator.Next(LowestDivisorExponent, HighestDivisorExponent + 1);
            TwoIntDecimal Dividend = CreateRandom(generator, DivisorExponent + Difference);
            TwoIntDecimal Divisor = CreateRandom(generator, DivisorExponent);

            (int Mantissa, int Exponent) Expected = GetExactRemainder(Dividend, Divisor);
            TwoIntDecimal Actual = Dividend % Divisor;
            if ((Actual.Mantissa != Expected.Mantissa) || (Actual.Exponent != Expected.Exponent))
            {
                Mismatches.Add($"{Describe(Dividend)} % {Describe(Divisor)} gave {Describe(Actual)}, not "
                    + $"({Expected.Mantissa}, {Expected.Exponent})");
            }
        }
        return CreateResult(testName, Mismatches);
    }

    /* The exact remainder, worked out apart from TwoIntDecimal, as components. Both operands are whole numbers
     * of the divisor's unit, 10^(divisor's exponent - 8), so with d the difference of the exponents the
     * remainder is (A * 10^d) mod B of their mantissas' magnitudes in that unit, with the dividend's sign. It is
     * normalised to nine digits, and is zero when too small for the format. */
    private static (int Mantissa, int Exponent) GetExactRemainder(TwoIntDecimal dividend, TwoIntDecimal divisor)
    {
        if (dividend.Exponent < divisor.Exponent)
        {
            return (dividend.Mantissa, dividend.Exponent);
        }

        BigInteger Divisor = BigInteger.Abs(divisor.Mantissa);
        BigInteger Remainder = BigInteger.Abs(dividend.Mantissa)
            * BigInteger.ModPow(10, dividend.Exponent - divisor.Exponent, Divisor) % Divisor;
        if (Remainder.IsZero)
        {
            return (0, 0);
        }

        int Shift = TwoIntDecimal.MANTISSA_DIGIT_COUNT - Remainder.ToString().Length;
        int Exponent = divisor.Exponent - Shift;
        if (Exponent < TwoIntDecimal.MIN_EXPONENT)
        {
            return (0, 0);
        }
        int Magnitude = (int)(Remainder * BigInteger.Pow(10, Shift));
        return ((dividend.Mantissa < 0) ? -Magnitude : Magnitude, Exponent);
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
    private static FailedTestResult? CheckPow(string dec, string power, string expected)
    {
        TwoIntDecimal Actual = TwoIntDecimalMath.Pow(TwoIntDecimal.Parse(dec), TwoIntDecimal.Parse(power));
        if (IsSameValue(Actual, TwoIntDecimal.Parse(expected)))
        {
            return null;
        }
        return new($"{dec} to the power of {power} is {expected}", $"got {Actual} {Describe(Actual)}");
    }

    /* One value multiplied by a power of ten, with the value and the result expected written as text. */
    private static FailedTestResult? CheckScale(string dec, int power, string expected)
    {
        TwoIntDecimal Actual = TwoIntDecimal.ScaleByPowerOfTen(TwoIntDecimal.Parse(dec), power);
        if (IsSameValue(Actual, TwoIntDecimal.Parse(expected)))
        {
            return null;
        }
        return new($"{dec} times 10 to the power of {power} is {expected}", $"got {Actual} {Describe(Actual)}");
    }

    /* Ten to a power, with the power and the result expected written as text. */
    private static FailedTestResult? CheckExp10(string power, string expected)
    {
        TwoIntDecimal Actual = TwoIntDecimalMath.Exp10(TwoIntDecimal.Parse(power));
        if (IsSameValue(Actual, TwoIntDecimal.Parse(expected)))
        {
            return null;
        }
        return new($"10 to the power of {power} is {expected}", $"got {Actual} {Describe(Actual)}");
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
        FailedTestResult?[] Results = new FailedTestResult?[]
        {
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
            CheckRandomRemainders("random remainders, exponents differing by up to the digit step limit",
                Generator, 0, DIGIT_STEP_LIMIT),
            CheckRandomRemainders("random remainders, exponents differing by more than the digit step limit",
                Generator, DIGIT_STEP_LIMIT + 1, LONG_DIFFERENCE_LIMIT),
            CheckRandomRemainders("random remainders, exponents differing by up to the widest the format has",
                Generator, LONG_DIFFERENCE_LIMIT + 1, TwoIntDecimal.MAX_EXPONENT - TwoIntDecimal.MIN_EXPONENT),
            CheckRandomRemainders("random remainders, dividends of the smaller exponent", Generator,
                -LONG_DIFFERENCE_LIMIT, -1),
            CheckOddIntegers(),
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
            CheckExp10("-2000000000", "0")
        };
        return new(Results.Length, Results.OfType<FailedTestResult>().ToArray());
    }
}