using System.Numerics;
using KeigValCompiler.Datapack.DecimalRuntime;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Semantician;

namespace KeigValCompilerTest;

/* Checks every constant of the decimal runtime which stands for an irrational number, each entry of its tables
 * and the programs' own constants, against its definition, worked out again by HighPrecision to sixty digits:
 * an int has to be the nearest one, and a float the nearest float, bit for bit. A table of the runtime with no
 * definition here fails, so that none goes unchecked. HighPrecision is checked first, against published digits
 * of ln 10 and of e. */
internal class DecimalTableTester : ICodeTester
{
    // Static fields.
    /* ln 10 and e, to fifty places. */
    private const string LN_10_DIGITS = "230258509299404568401799145468436420760110148862877";
    private const string E_DIGITS = "271828182845904523536028747135266249775724709369995";
    private const int PUBLISHED_PLACES = 50;

    private const int MISMATCHES_SHOWN = 5;
    private const int LIMB_DIGITS = TwoIntDecimal.MANTISSA_DIGIT_COUNT;

    private static readonly BigInteger MANTISSA_SCALE = TwoIntDecimal.MIN_MANTISSA;
    private static readonly BigInteger LIMB_SCALE = TwoIntDecimal.MANTISSA_LIMIT;


    // Fields.
    public string Name => "Decimal tables";


    // Private static methods.
    /* Definitions: what entry k of each table stands for, in HighPrecision's fixed point. */
    private static Dictionary<ProviderTable, Func<int, BigInteger>> GetDefinitions()
    {
        int Steps = DecimalTables.POWER_OF_TEN_STEPS;
        BigInteger[] PowersOfTen = Enumerable.Range(0, Steps)
            .Select(Step => HighPrecision.Pow10(HighPrecision.FromFraction(Step, Steps)) * MANTISSA_SCALE)
            .ToArray();
        return new()
        {
            [DecimalTables.POWERS_OF_TEN] = Step => PowersOfTen[Step],
            [DecimalTables.POWER_OF_TEN_RESIDUALS] = Step => PowersOfTen[Step]
                - HighPrecision.FromInteger(HighPrecision.RoundToInteger(PowersOfTen[Step])),
            [DecimalTables.POWER_OF_TEN_SLOPES] = Step => HighPrecision.Multiply(PowersOfTen[Step],
                HighPrecision.LN_10) / DecimalTables.SLOPE_DIVISOR
        };
    }

    /* Checks. */
    private static FailedTestResult? CheckPublishedDigits(string testName, BigInteger value, string digits)
    {
        BigInteger Kept = value / BigInteger.Pow(10, HighPrecision.DIGITS - PUBLISHED_PLACES);
        return (Kept.ToString() == digits) ? null : new(testName, $"gave {Kept}, not {digits}");
    }

    /* Every entry of a table, against its definition. */
    private static FailedTestResult? CheckTable(ProviderTable table, Func<int, BigInteger>? definition)
    {
        string TestName = $"the table \"{table.DebugName}\"";
        if (definition == null)
        {
            return new(TestName, "has no definition to be checked against");
        }

        List<string> Mismatches = new();
        for (int Step = 0; Step < table.Count; Step++)
        {
            BigInteger Exact = definition(Step);
            if (table is IntTable Ints)
            {
                BigInteger Expected = HighPrecision.RoundToInteger(Exact);
                if (Ints.Entries[Step] != Expected)
                {
                    Mismatches.Add($"entry {Step} is {Ints.Entries[Step]}, not {Expected}");
                }
            }
            else if (table is FloatTable Floats)
            {
                float Expected = HighPrecision.RoundToFloat(Exact);
                if (BitConverter.SingleToInt32Bits(Floats.Entries[Step])
                    != BitConverter.SingleToInt32Bits(Expected))
                {
                    Mismatches.Add($"entry {Step} is {Floats.Entries[Step]:R}, not {Expected:R}");
                }
            }
        }
        return CreateResult(TestName, Mismatches);
    }

    private static FailedTestResult? CheckFloat(string testName, float actual, BigInteger exact)
    {
        float Expected = HighPrecision.RoundToFloat(exact);
        return (BitConverter.SingleToInt32Bits(actual) == BitConverter.SingleToInt32Bits(Expected)) ? null
            : new(testName, $"is {actual:R}, not {Expected:R}");
    }

    /* log10(e) to 27 digits, as the three ints of nine the exponential holds it in. */
    private static FailedTestResult? CheckLog10OfE()
    {
        BigInteger Log10OfE = HighPrecision.FromFraction(HighPrecision.ONE, HighPrecision.LN_10);
        BigInteger Digits = HighPrecision.RoundToInteger(Log10OfE * BigInteger.Pow(LIMB_SCALE, 3));
        int[] Expected =
        {
            (int)(Digits / (LIMB_SCALE * LIMB_SCALE)), (int)(Digits / LIMB_SCALE % LIMB_SCALE),
            (int)(Digits % LIMB_SCALE)
        };
        int[] Actual =
        {
            DecimalExponential.LOG10_E_HIGH, DecimalExponential.LOG10_E_MIDDLE, DecimalExponential.LOG10_E_LOW
        };
        return Expected.SequenceEqual(Actual) ? null : new($"log10(e) to {3 * LIMB_DIGITS} digits",
            $"is held as {string.Join(" ", Actual)}, not {string.Join(" ", Expected)}");
    }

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
        Dictionary<ProviderTable, Func<int, BigInteger>> Definitions = GetDefinitions();
        List<FailedTestResult?> Results = new()
        {
            CheckPublishedDigits("HighPrecision's ln 10", HighPrecision.LN_10, LN_10_DIGITS),
            CheckPublishedDigits("HighPrecision's e", HighPrecision.Exp(HighPrecision.ONE), E_DIGITS)
        };
        foreach (ProviderTable Table in DecimalTables.ALL)
        {
            Results.Add(CheckTable(Table, Definitions.GetValueOrDefault(Table)));
        }
        Results.Add(CheckLog10OfE());
        Results.Add(CheckFloat("ln 10 per unit of 10^-9", DecimalExponential.LN_10_PER_UNIT,
            HighPrecision.LN_10 / LIMB_SCALE));
        Results.Add(CheckFloat("ln 10 per unit of 10^-18", DecimalExponential.LN_10_PER_LOW_UNIT,
            HighPrecision.LN_10 / (LIMB_SCALE * LIMB_SCALE)));
        return new(Results.Count, Results.OfType<FailedTestResult>().ToArray());
    }
}
