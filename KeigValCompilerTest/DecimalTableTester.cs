using System.Numerics;
using KeigValCompiler.Datapack.DecimalRuntime;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Semantician;

namespace KeigValCompilerTest;

/* Checks every constant of the decimal runtime which stands for an irrational number, each entry of its tables
 * and the programs' own constants, against its definition, worked out again by HighPrecision to sixty digits:
 * an int has to be the nearest one, and a float the nearest float, bit for bit. A table of DecimalTables.ALL
 * with no definition here fails, and TwoIntDecimalTester checks that every table a program looks up is in ALL,
 * so that none goes unchecked. HighPrecision is checked first, against published digits of ln 10, e and pi. */
internal class DecimalTableTester : ICodeTester
{
    // Static fields.
    /* ln 10, e and pi, to fifty places. */
    private const string LN_10_DIGITS = "230258509299404568401799145468436420760110148862877";
    private const string E_DIGITS = "271828182845904523536028747135266249775724709369995";
    private const string PI_DIGITS = "314159265358979323846264338327950288419716939937510";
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

    /* 2/pi's digits past its first nine are kept to four. */
    private static readonly BigInteger TRIGONOMETRIC_REST_SCALE = 10_000;

    /* DecimalBlocks.Product takes magnitudes below 2^30. */
    private static readonly BigInteger PRODUCT_LIMIT = BigInteger.Pow(2, 30);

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
            Definitions[Base.StepResiduals] = Index => SnapToZero(GetNextDigits(Logarithms[Index]));
            if (Base == DecimalLogarithm.BASE_TEN)
            {
                Definitions[DecimalTables.LOG10_STEP_MIDDLES] = Index => GetNextDigits(Logarithms[Index]);
                Definitions[DecimalTables.LOG10_STEP_LOW_RESIDUALS] = Index =>
                    SnapToZero(GetNextDigits(GetNextDigits(Logarithms[Index])));
            }
        }

        /* A power's second reduction: log10(10^4 / s) * 10^9 for s = round(10^7 / (1000 + c)), held at index
         * c + 48. */
        BigInteger[] FineLogarithms = Enumerable.Range(0, DecimalTables.LOG10_FINE_STEPS.Count)
            .Select(Index => HighPrecision.FromFraction(HighPrecision.Ln(HighPrecision.FromFraction(
                DecimalTables.FINE_MULTIPLIER_SCALE, GetFineMultiplier(DecimalTables.FIRST_FINE_STEP + Index))),
                HighPrecision.LN_10) * LIMB_SCALE)
            .ToArray();
        Definitions[DecimalTables.LOG10_FINE_STEPS] = Index => FineLogarithms[Index];
        Definitions[DecimalTables.LOG10_FINE_STEP_MIDDLES] = Index => GetNextDigits(FineLogarithms[Index]);
        Definitions[DecimalTables.LOG10_FINE_STEP_RESIDUALS] = Index =>
            SnapToZero(GetNextDigits(GetNextDigits(FineLogarithms[Index])));

        /* sin and cos at whole numbers of the trigonometric step, times 10^9. */
        BigInteger GetAngle(int index) => index * (HighPrecision.ONE / LIMB_SCALE)
            * DecimalTables.TRIGONOMETRY_STEP;
        Definitions[DecimalTables.SINES] = Index => HighPrecision.Sin(GetAngle(Index)) * LIMB_SCALE;
        Definitions[DecimalTables.SINE_LOWS] = Index =>
            GetNextDigits(HighPrecision.Sin(GetAngle(Index)) * LIMB_SCALE);
        Definitions[DecimalTables.COSINES] = Index => HighPrecision.Cos(GetAngle(Index)) * LIMB_SCALE;
        Definitions[DecimalTables.COSINE_LOWS] = Index =>
            GetNextDigits(HighPrecision.Cos(GetAngle(Index)) * LIMB_SCALE);

        /* atan(j / 10), times 10^9. */
        BigInteger GetArcTangent(int index) =>
            HighPrecision.Atan(HighPrecision.FromFraction(index, DecimalTables.ARCTANGENT_STEPS)) * LIMB_SCALE;
        Definitions[DecimalTables.ARCTANGENTS] = GetArcTangent;
        Definitions[DecimalTables.ARCTANGENT_LOWS] = Index => GetNextDigits(GetArcTangent(Index));

        /* e^(j/8) / 2 and e^(-j/8) / 2, times 10^(9 - s) for the step's scale s. */
        BigInteger GetHalfExponential(int index, int sign) => HighPrecision.Exp(HighPrecision.FromFraction(
            sign * index, DecimalTables.HYPERBOLIC_STEPS)) * LIMB_SCALE
            / (2 * BigInteger.Pow(10, GetHyperbolicScale(index)));
        Definitions[DecimalTables.HALF_EXPONENTIALS] = Index => GetHalfExponential(Index, 1);
        Definitions[DecimalTables.HALF_EXPONENTIAL_LOWS] = Index => GetNextDigits(GetHalfExponential(Index, 1));
        Definitions[DecimalTables.HALF_INVERSE_EXPONENTIALS] = Index => GetHalfExponential(Index, -1);
        Definitions[DecimalTables.HALF_INVERSE_EXPONENTIAL_LOWS] = Index =>
            GetNextDigits(GetHalfExponential(Index, -1));
        return Definitions;
    }

    /* The scale of a hyperbolic step, as DecimalHyperbolic works it out: 0 below the first scaled step, 1 below
     * the step from which it is 2, and 2 from there on. */
    private static int GetHyperbolicScale(int index) => (index < DecimalTables.HYPERBOLIC_TENTH_SCALE_STEP) ? 0
        : ((index < DecimalTables.HYPERBOLIC_HUNDREDTH_SCALE_STEP) ? 1 : 2);

    /* Logarithms. */
    /* 10^(9 - k), the steps' table's units per unit of the logarithm. */
    private static BigInteger GetSlopeScale(LogarithmBase logBase) =>
        BigInteger.Pow(10, LIMB_DIGITS - logBase.UnitOffset);

    /* What a value in fixed point leaves past its nearest int, times 10^9: the next nine digits, as an entry of
     * the table after it holds them. */
    private static BigInteger GetNextDigits(BigInteger value) =>
        (value - HighPrecision.FromInteger(HighPrecision.RoundToInteger(value))) * LIMB_SCALE;

    /* round(10^7 / (1000 + c)), the multiplier of a power's second reduction. */
    private static int GetFineMultiplier(int step)
    {
        int Divisor = DecimalTables.FINE_STEP_SCALE + step;
        int Scaled = DecimalTables.FINE_STEP_SCALE * DecimalTables.FINE_MULTIPLIER_SCALE;
        return (Scaled + (Divisor / 2)) / Divisor;
    }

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

    /* ln 10's whole part and 18 digits after the point, as two ints of nine, and what they leave, in units of
     * the last of them; log10(e)'s four digits after its first nine, rounded; and each hyperbolic step's scale
     * s: 10^-s cosh(j/8) is above 0.1, so that the sums keep their digits, and its int in units of 10^-9 below
     * 2^30, as Product takes it, and s is 0 wherever cosh(j/8) itself is that small. */
    private static IEnumerable<FailedTestResult?> CheckHyperbolicConstants()
    {
        FailedTestResult? CheckInt(string testName, int actual, BigInteger expected) =>
            (actual == expected) ? null : new(testName, $"is {actual}, not {expected}");
        BigInteger LnScaled = HighPrecision.LN_10 * LIMB_SCALE * LIMB_SCALE;
        BigInteger LnDigits = LnScaled / HighPrecision.ONE;
        BigInteger LnFraction = LnDigits % (LIMB_SCALE * LIMB_SCALE);
        yield return CheckInt("ln 10's whole part", DecimalHyperbolic.LN_10_WHOLE,
            LnDigits / (LIMB_SCALE * LIMB_SCALE));
        yield return CheckInt("ln 10's first nine digits after the point", DecimalHyperbolic.LN_10_FIRST,
            LnFraction / LIMB_SCALE);
        yield return CheckInt("ln 10's next nine digits", DecimalHyperbolic.LN_10_SECOND,
            LnFraction % LIMB_SCALE);
        yield return CheckFloat("what ln 10's 18 digits after the point leave", DecimalHyperbolic.LN_10_REST,
            LnScaled - HighPrecision.FromInteger(LnDigits));

        BigInteger Log10OfE = HighPrecision.FromFraction(HighPrecision.ONE, HighPrecision.LN_10) * LIMB_SCALE;
        yield return CheckInt("log10(e)'s first nine digits", DecimalExponential.LOG10_E_HIGH,
            Log10OfE / HighPrecision.ONE);
        yield return CheckInt("log10(e)'s next four digits", DecimalHyperbolic.LOG10_E_SECOND,
            HighPrecision.RoundToInteger((Log10OfE - HighPrecision.FromInteger(Log10OfE / HighPrecision.ONE))
                * TRIGONOMETRIC_REST_SCALE));

        for (int Index = 0; Index < DecimalTables.HALF_EXPONENTIALS.Count; Index++)
        {
            BigInteger Step = HighPrecision.FromFraction(Index, DecimalTables.HYPERBOLIC_STEPS);
            BigInteger Units = (HighPrecision.Exp(Step) + HighPrecision.Exp(-Step)) / 2 * LIMB_SCALE;
            int Exponent = GetHyperbolicScale(Index);
            BigInteger Scaled = Units / BigInteger.Pow(10, Exponent);
            bool IsInScale = (Scaled * 10 > HighPrecision.FromInteger(LIMB_SCALE))
                && (Scaled < HighPrecision.FromInteger(PRODUCT_LIMIT))
                && ((Exponent == 0) || (Units >= HighPrecision.FromInteger(PRODUCT_LIMIT)));
            yield return IsInScale ? null : new($"the scale of hyperbolic step {Index}",
                $"10^-{Exponent} cosh({Index}/8) is not above 0.1 and below 2^30 / 10^9, or needs no scale");
        }
    }

    /* The power's series coefficients, log10(e) / k: for k from 2 to 4 the highest nine of its 27 digits as an
     * int, for k = 2 the next nine as one too, and what those leave, which for k = 2 is the last nine, as a
     * float; and from 5 to 7 the coefficient as a float. */
    private static IEnumerable<FailedTestResult?> CheckPowerCoefficients()
    {
        BigInteger Log10OfE = HighPrecision.FromFraction(HighPrecision.ONE, HighPrecision.LN_10);
        BigInteger GetLimbs(int divisor) => HighPrecision.RoundToInteger(Log10OfE / divisor
            * BigInteger.Pow(LIMB_SCALE, 3));
        FailedTestResult? CheckInt(string testName, int actual, BigInteger expected) =>
            (actual == expected) ? null : new(testName, $"is {actual}, not {expected}");
        /* What a coefficient leaves past its highest ints, the ints given as one number, in units of the last
         * of them, times 10^9. */
        BigInteger GetRest(int divisor, BigInteger kept, int intCount) => (Log10OfE / divisor
            * BigInteger.Pow(LIMB_SCALE, intCount + 1)) - HighPrecision.FromInteger(kept * LIMB_SCALE);

        BigInteger Half = GetLimbs(2);
        BigInteger HalfHigh = Half / (LIMB_SCALE * LIMB_SCALE);
        BigInteger HalfMiddle = Half / LIMB_SCALE % LIMB_SCALE;
        yield return CheckInt("log10(e) / 2's highest nine digits", DecimalPower.HALF_LOG10_E_HIGH, HalfHigh);
        yield return CheckInt("log10(e) / 2's next nine digits", DecimalPower.HALF_LOG10_E_MIDDLE, HalfMiddle);
        yield return CheckFloat("what log10(e) / 2 leaves past eighteen digits", DecimalPower.HALF_LOG10_E_LOW,
            GetRest(2, (HalfHigh * LIMB_SCALE) + HalfMiddle, 2));
        (int Divisor, int High, float Remainder)[] Coefficients =
        {
            (3, DecimalPower.THIRD_LOG10_E_HIGH, DecimalPower.THIRD_LOG10_E_REST),
            (4, DecimalPower.QUARTER_LOG10_E_HIGH, DecimalPower.QUARTER_LOG10_E_REST)
        };
        foreach ((int Divisor, int High, float Remainder) in Coefficients)
        {
            BigInteger ExpectedHigh = GetLimbs(Divisor) / (LIMB_SCALE * LIMB_SCALE);
            yield return CheckInt($"log10(e) / {Divisor}'s highest nine digits", High, ExpectedHigh);
            yield return CheckFloat($"what log10(e) / {Divisor} leaves past nine digits", Remainder,
                GetRest(Divisor, ExpectedHigh, 1));
        }
        yield return CheckFloat("log10(e) / 5", DecimalPower.FIFTH_LOG10_E, Log10OfE / 5);
        yield return CheckFloat("log10(e) / 6", DecimalPower.SIXTH_LOG10_E, Log10OfE / 6);
        yield return CheckFloat("log10(e) / 7", DecimalPower.SEVENTH_LOG10_E, Log10OfE / 7);
    }

    /* pi/2's 27 digits after the point, as three ints of nine, and what they leave, in units of the last of
     * them; pi's whole part and 18 digits after the point, which the inverse functions hold as two ints; 2/pi's
     * first nine digits and its next four, rounded; and the trigonometric and hyperbolic series' coefficients
     * after h^2, those of cos h - 1, sin h - h, cosh h - 1 and sinh h - h, times 10^-9. */
    private static IEnumerable<FailedTestResult?> CheckTrigonometricConstants()
    {
        FailedTestResult? CheckInt(string testName, int actual, BigInteger expected) =>
            (actual == expected) ? null : new(testName, $"is {actual}, not {expected}");
        BigInteger HalfPiFraction = (HighPrecision.PI / 2) - HighPrecision.ONE;
        BigInteger HalfPiScaled = HalfPiFraction * BigInteger.Pow(LIMB_SCALE, 3);
        BigInteger HalfPiDigits = HalfPiScaled / HighPrecision.ONE;
        yield return CheckInt("pi/2's first nine digits after the point", DecimalTrigonometry.HALF_PI_FIRST,
            HalfPiDigits / (LIMB_SCALE * LIMB_SCALE));
        yield return CheckInt("pi/2's next nine digits", DecimalTrigonometry.HALF_PI_SECOND,
            HalfPiDigits / LIMB_SCALE % LIMB_SCALE);
        yield return CheckInt("pi/2's nine digits after those", DecimalTrigonometry.HALF_PI_THIRD,
            HalfPiDigits % LIMB_SCALE);
        yield return CheckFloat("what pi/2's 27 digits after the point leave", DecimalTrigonometry.HALF_PI_REST,
            HalfPiScaled - HighPrecision.FromInteger(HalfPiDigits));

        BigInteger PiDigits = HighPrecision.PI * LIMB_SCALE * LIMB_SCALE / HighPrecision.ONE;
        yield return CheckInt("pi's whole part", DecimalInverseTrigonometry.PI_WHOLE,
            PiDigits / (LIMB_SCALE * LIMB_SCALE));
        yield return CheckInt("pi's first nine digits after the point", DecimalInverseTrigonometry.PI_FIRST,
            PiDigits / LIMB_SCALE % LIMB_SCALE);
        yield return CheckInt("pi's next nine digits", DecimalInverseTrigonometry.PI_SECOND,
            PiDigits % LIMB_SCALE);

        BigInteger TwoOverPiScaled = HighPrecision.FromFraction(2 * HighPrecision.ONE, HighPrecision.PI)
            * LIMB_SCALE;
        BigInteger TwoOverPiFirst = TwoOverPiScaled / HighPrecision.ONE;
        yield return CheckInt("2/pi's first nine digits", DecimalTrigonometry.TWO_OVER_PI_FIRST,
            TwoOverPiFirst);
        yield return CheckInt("2/pi's next four digits", DecimalTrigonometry.TWO_OVER_PI_SECOND,
            HighPrecision.RoundToInteger((TwoOverPiScaled - HighPrecision.FromInteger(TwoOverPiFirst))
                * TRIGONOMETRIC_REST_SCALE));

        (string Name, float Actual, int Numerator, int Denominator)[] Coefficients =
        {
            ("sin h's coefficient of h^3", DecimalTrigonometry.SINE_THIRD, -1, 6),
            ("cos h's coefficient of h^4", DecimalTrigonometry.COSINE_FOURTH, 1, 24),
            ("sin h's coefficient of h^5", DecimalTrigonometry.SINE_FIFTH, 1, 120),
            ("cos h's coefficient of h^6", DecimalTrigonometry.COSINE_SIXTH, -1, 720),
            ("sin h's coefficient of h^7", DecimalTrigonometry.SINE_SEVENTH, -1, 5040),
            ("sinh h's coefficient of h^3", DecimalTrigonometry.HYPERBOLIC_THIRD, 1, 6),
            ("cosh h's coefficient of h^4", DecimalTrigonometry.HYPERBOLIC_FOURTH, 1, 24),
            ("sinh h's coefficient of h^5", DecimalTrigonometry.HYPERBOLIC_FIFTH, 1, 120),
            ("cosh h's coefficient of h^6", DecimalTrigonometry.HYPERBOLIC_SIXTH, 1, 720),
            ("sinh h's coefficient of h^7", DecimalTrigonometry.HYPERBOLIC_SEVENTH, 1, 5040)
        };
        foreach ((string Name, float Actual, int Numerator, int Denominator) in Coefficients)
        {
            yield return CheckFloat($"{Name} times 10^-9", Actual,
                HighPrecision.FromFraction(Numerator, Denominator * LIMB_SCALE));
        }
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
            CheckPublishedDigits("HighPrecision's e", HighPrecision.Exp(HighPrecision.ONE), E_DIGITS),
            CheckPublishedDigits("HighPrecision's pi", HighPrecision.PI, PI_DIGITS)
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
        Results.AddRange(CheckPowerCoefficients());
        Results.AddRange(CheckTrigonometricConstants());
        Results.AddRange(CheckHyperbolicConstants());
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
