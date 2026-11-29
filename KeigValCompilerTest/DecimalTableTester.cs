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

    /* A residual of an entry whose exact value has nine digits, such as log2(100 / 25) = 2, comes out of the
     * fixed point a few units of its last place from 0 rather than 0 itself, and is taken to be 0 below this
     * many places. */
    private const int EXACT_PLACES = 40;

    private static readonly BigInteger MANTISSA_SCALE = TwoIntDecimal.MIN_MANTISSA;
    private static readonly BigInteger LIMB_SCALE = TwoIntDecimal.MANTISSA_LIMIT;

    /* The cube roots of 10^16 and 10^17 are 10^5 times those of 10 and 100, since HighPrecision's exponential
     * takes arguments up to 10 only; the cube root's seed correction is 10^(17/24576). */
    private static readonly BigInteger CUBE_ROOT_SHIFT = 100_000;
    private static readonly BigInteger CUBE_ROOT_OF_E18 = 1_000_000;
    private const int SEED_CORRECTION_NUMERATOR = 17;
    private const int SEED_CORRECTION_DENOMINATOR = 24_576;

    /* The logarithms' bases, each with ln b. */
    private static readonly (LogarithmBase Base, BigInteger BaseLogarithm)[] LOGARITHM_BASES =
    {
        (DecimalLogarithm.BASE_TEN, HighPrecision.LN_10), (DecimalLogarithm.BASE_E, HighPrecision.ONE),
        (DecimalLogarithm.BASE_TWO, HighPrecision.LN_2)
    };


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
        Dictionary<ProviderTable, Func<int, BigInteger>> Definitions = new()
        {
            [DecimalTables.POWERS_OF_TEN] = Step => PowersOfTen[Step],
            [DecimalTables.POWER_OF_TEN_RESIDUALS] = Step => PowersOfTen[Step]
                - HighPrecision.FromInteger(HighPrecision.RoundToInteger(PowersOfTen[Step])),
            [DecimalTables.POWER_OF_TEN_SLOPES] = Step => HighPrecision.Multiply(PowersOfTen[Step],
                HighPrecision.LN_10) / DecimalTables.SLOPE_DIVISOR
        };
        foreach ((LogarithmBase Base, BigInteger BaseLogarithm) in LOGARITHM_BASES)
        {
            /* log_b(100 / R) for the step R of each entry, in the units of the steps' table. */
            BigInteger[] Logarithms = Enumerable.Range(0, Base.Steps.Count)
                .Select(Index => HighPrecision.FromFraction(HighPrecision.Ln(HighPrecision.FromFraction(100,
                    DecimalTables.LOGARITHM_FIRST_STEP + Index)), BaseLogarithm) * GetSlopeScale(Base))
                .ToArray();
            Definitions[Base.Steps] = Index => Logarithms[Index];
            Definitions[Base.StepResiduals] = Index => SnapToZero((Logarithms[Index]
                - HighPrecision.FromInteger(HighPrecision.RoundToInteger(Logarithms[Index]))) * LIMB_SCALE);
        }
        return Definitions;
    }

    /* Logarithms. */
    /* 10^(9 - k), the steps' table's units per unit of the logarithm. */
    private static BigInteger GetSlopeScale(LogarithmBase logBase) =>
        BigInteger.Pow(10, LIMB_DIGITS - logBase.UnitOffset);

    private static BigInteger SnapToZero(BigInteger value)
    {
        BigInteger Smallest = BigInteger.Pow(10, HighPrecision.DIGITS - EXACT_PLACES);
        return (BigInteger.Abs(value) < Smallest) ? BigInteger.Zero : value;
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

    /* A logarithm's slope, log_b(e) 10^(9 - k) = 10^(9 - k) / ln b, as its int part and a tenth of the rest,
     * and its series' scale, log_b(e) 10^(18 - k). */
    private static FailedTestResult? CheckLogarithmConstants(LogarithmBase logBase, BigInteger baseLogarithm)
    {
        BigInteger Slope = HighPrecision.FromFraction(HighPrecision.ONE, baseLogarithm)
            * GetSlopeScale(logBase);
        BigInteger SlopeHigh = HighPrecision.FloorDivide(Slope, HighPrecision.ONE);
        List<string> Mismatches = new();
        if (logBase.SlopeHigh != SlopeHigh)
        {
            Mismatches.Add($"its slope's int part is {logBase.SlopeHigh}, not {SlopeHigh}");
        }
        float SlopeRest = HighPrecision.RoundToFloat(SnapToZero((Slope - HighPrecision.FromInteger(SlopeHigh))
            / 10));
        if (BitConverter.SingleToInt32Bits(logBase.SlopeRest) != BitConverter.SingleToInt32Bits(SlopeRest))
        {
            Mismatches.Add($"its slope's rest is {logBase.SlopeRest:R}, not {SlopeRest:R}");
        }
        float SeriesScale = HighPrecision.RoundToFloat(Slope * LIMB_SCALE);
        if (BitConverter.SingleToInt32Bits(logBase.SeriesScale) != BitConverter.SingleToInt32Bits(SeriesScale))
        {
            Mismatches.Add($"its series' scale is {logBase.SeriesScale:R}, not {SeriesScale:R}");
        }
        return CreateResult($"the constants of {logBase.Name}", Mismatches);
    }

    /* The series' coefficients, 1/3 to 1/8. */
    private static FailedTestResult? CheckSeriesCoefficients()
    {
        List<string> Mismatches = new();
        for (int Index = 0; Index < DecimalLogarithm.SERIES_COEFFICIENTS.Count; Index++)
        {
            int Power = Index + 3;
            float Expected = HighPrecision.RoundToFloat(HighPrecision.FromFraction(1, Power));
            if (BitConverter.SingleToInt32Bits(DecimalLogarithm.SERIES_COEFFICIENTS[Index])
                != BitConverter.SingleToInt32Bits(Expected))
            {
                Mismatches.Add($"1/{Power} is {DecimalLogarithm.SERIES_COEFFICIENTS[Index]:R}, "
                    + $"not {Expected:R}");
            }
        }
        return CreateResult("the logarithms' series coefficients", Mismatches);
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
        foreach ((LogarithmBase Base, BigInteger BaseLogarithm) in LOGARITHM_BASES)
        {
            Results.Add(CheckLogarithmConstants(Base, BaseLogarithm));
        }
        Results.Add(CheckSeriesCoefficients());
        Results.Add(CheckFloat("the cube root's seed correction", DecimalCubeRoot.SEED_CORRECTION,
            HighPrecision.Pow10(HighPrecision.FromFraction(SEED_CORRECTION_NUMERATOR,
                SEED_CORRECTION_DENOMINATOR))));
        Results.Add(CheckFloat("the cube root of 10^16", DecimalCubeRoot.CUBE_ROOT_OF_E16,
            CUBE_ROOT_SHIFT * HighPrecision.Pow10(HighPrecision.FromFraction(1, 3))));
        Results.Add(CheckFloat("the cube root of 10^17", DecimalCubeRoot.CUBE_ROOT_OF_E17,
            CUBE_ROOT_SHIFT * HighPrecision.Pow10(HighPrecision.FromFraction(2, 3))));
        Results.Add(CheckFloat("the cube root of 10^18", DecimalCubeRoot.CUBE_ROOT_OF_E18,
            HighPrecision.FromInteger(CUBE_ROOT_OF_E18)));
        return new(Results.Count, Results.OfType<FailedTestResult>().ToArray());
    }
}
