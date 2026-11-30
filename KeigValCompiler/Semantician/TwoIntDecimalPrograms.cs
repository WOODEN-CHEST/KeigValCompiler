using KeigValCompiler.Datapack.DecimalRuntime;
using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Semantician;

/* The decimal programs which TwoIntDecimal and TwoIntDecimalMath run to work out constants, each built once.
 * They read their operands from the registers "a" and "b", and an int operand from "a.i", and leave a decimal
 * result in "r" or an int one in "r.i". A run sets the operands' registers, runs the program, which throws
 * where a command would fail in game, and takes the result as it is, since every program normalises its own. */
internal static class TwoIntDecimalPrograms
{
    // Static fields.
    private static readonly DecimalRegisters FIRST = new("a");
    private static readonly DecimalRegisters SECOND = new("b");
    private static readonly DecimalRegisters RESULT = new("r");
    private static readonly Register INT_OPERAND = new("a.i");
    private static readonly Register INT_RESULT = new("r.i");

    /* Conversions. */
    private static readonly ProviderProgram NORMALIZE = DecimalConversion.NormalizeProgram(
        Score(FIRST.Mantissa), Score(FIRST.Exponent), RESULT);
    private static readonly ProviderProgram SCALE = DecimalConversion.ScaleProgram(FIRST.ToOperand(),
        Score(INT_OPERAND), RESULT);
    private static readonly ProviderProgram FROM_INT = DecimalConversion.FromIntProgram(Score(INT_OPERAND),
        RESULT);
    private static readonly ProviderProgram TO_INT = BuildIntProgram("to int",
        DecimalConversion.ToInt(FIRST.ToOperand()));

    /* Arithmetic. */
    private static readonly ProviderProgram NEGATE = DecimalArithmetic.NegateProgram(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram ADD = DecimalArithmetic.AddProgram(FIRST.ToOperand(),
        SECOND.ToOperand(), RESULT, false);
    private static readonly ProviderProgram SUBTRACT = DecimalArithmetic.AddProgram(FIRST.ToOperand(),
        SECOND.ToOperand(), RESULT, true);
    private static readonly ProviderProgram MULTIPLY = DecimalArithmetic.MultiplyProgram(FIRST.ToOperand(),
        SECOND.ToOperand(), RESULT);
    private static readonly ProviderProgram DIVIDE = DecimalArithmetic.DivideProgram(FIRST.ToOperand(),
        SECOND.ToOperand(), RESULT);
    private static readonly ProviderProgram REMAINDER = DecimalRemainder.RemainderProgram(FIRST.ToOperand(),
        SECOND.ToOperand(), RESULT);
    private static readonly ProviderProgram SQUARE_ROOT = DecimalSquareRoot.SquareRootProgram(FIRST.ToOperand(),
        RESULT);

    /* The functions which approximate, within one unit in the last place. */
    private static readonly ProviderProgram CUBE_ROOT = DecimalCubeRoot.CubeRootProgram(FIRST.ToOperand(),
        RESULT);
    private static readonly ProviderProgram ROOT_N = DecimalPower.RootNProgram(FIRST.ToOperand(),
        Score(INT_OPERAND), RESULT);
    private static readonly ProviderProgram POW = DecimalPower.PowProgram(FIRST.ToOperand(), SECOND.ToOperand(),
        RESULT);
    private static readonly ProviderProgram EXP10 = DecimalExponential.Exp10Program(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram EXP = DecimalExponential.ExpProgram(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram LOG10 = DecimalLogarithm.Log10Program(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram LOG = DecimalLogarithm.LogProgram(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram LOG2 = DecimalLogarithm.Log2Program(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram LOG_WITH_BASE = DecimalLogarithm.LogWithBaseProgram(FIRST.ToOperand(),
        SECOND.ToOperand(), RESULT);
    private static readonly ProviderProgram SINE = DecimalTrigonometry.SinProgram(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram COSINE = DecimalTrigonometry.CosProgram(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram TANGENT = DecimalTrigonometry.TanProgram(FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram ARC_SINE = DecimalInverseTrigonometry.AsinProgram(FIRST.ToOperand(),
        RESULT);
    private static readonly ProviderProgram ARC_COSINE = DecimalInverseTrigonometry.AcosProgram(FIRST.ToOperand(),
        RESULT);
    private static readonly ProviderProgram ARC_TANGENT = DecimalInverseTrigonometry.AtanProgram(
        FIRST.ToOperand(), RESULT);
    private static readonly ProviderProgram POINT_ARC_TANGENT = DecimalInverseTrigonometry.Atan2Program(
        FIRST.ToOperand(), SECOND.ToOperand(), RESULT);
    private static readonly ProviderProgram HYPERBOLIC_SINE = DecimalHyperbolic.SinhProgram(FIRST.ToOperand(),
        RESULT);
    private static readonly ProviderProgram HYPERBOLIC_COSINE = DecimalHyperbolic.CoshProgram(FIRST.ToOperand(),
        RESULT);
    private static readonly ProviderProgram HYPERBOLIC_TANGENT = DecimalHyperbolic.TanhProgram(FIRST.ToOperand(),
        RESULT);

    /* Rounding. */
    private static readonly ProviderProgram TRUNCATE = DecimalRounding.RoundProgram(FIRST.ToOperand(),
        DecimalRoundingMode.TowardsZero, RESULT);
    private static readonly ProviderProgram FLOOR = DecimalRounding.RoundProgram(FIRST.ToOperand(),
        DecimalRoundingMode.Down, RESULT);
    private static readonly ProviderProgram CEILING = DecimalRounding.RoundProgram(FIRST.ToOperand(),
        DecimalRoundingMode.Up, RESULT);
    private static readonly ProviderProgram ROUND = DecimalRounding.RoundProgram(FIRST.ToOperand(),
        DecimalRoundingMode.HalfAwayFromZero, RESULT);
    private static readonly ProviderProgram ROUND_TO_DECIMALS = DecimalRounding.RoundToDecimalsProgram(
        FIRST.ToOperand(), Score(INT_OPERAND), RESULT);

    /* Comparison, each predicate stored as 1 or 0. */
    private static readonly ProviderProgram COMPARE = BuildIntProgram("compare",
        DecimalComparison.Compare(FIRST.ToOperand(), SECOND.ToOperand()));
    private static readonly ProviderProgram EQUAL = BuildIntProgram("equal",
        OneIf(DecimalComparison.AreEqual(FIRST.ToOperand(), SECOND.ToOperand())));
    private static readonly ProviderProgram LESS_THAN = BuildIntProgram("less than",
        OneIf(DecimalComparison.IsLessThan(FIRST.ToOperand(), SECOND.ToOperand())));
    private static readonly ProviderProgram LESS_THAN_OR_EQUAL = BuildIntProgram("less than or equal",
        OneIf(DecimalComparison.IsLessThanOrEqual(FIRST.ToOperand(), SECOND.ToOperand())));
    private static readonly ProviderProgram GREATER_THAN = BuildIntProgram("greater than",
        OneIf(DecimalComparison.IsGreaterThan(FIRST.ToOperand(), SECOND.ToOperand())));
    private static readonly ProviderProgram GREATER_THAN_OR_EQUAL = BuildIntProgram("greater than or equal",
        OneIf(DecimalComparison.IsGreaterThanOrEqual(FIRST.ToOperand(), SECOND.ToOperand())));


    // Internal static methods.
    /* Conversions. */
    internal static TwoIntDecimal Normalize(int mantissa, int exponent)
    {
        EvaluationContext Context = new();
        Context.Write(FIRST.Mantissa, mantissa);
        Context.Write(FIRST.Exponent, exponent);
        return RunForDecimal(NORMALIZE, Context);
    }

    internal static TwoIntDecimal Scale(TwoIntDecimal value, int power) =>
        RunForDecimal(SCALE, Bind(value, power));

    internal static TwoIntDecimal FromInt(int value)
    {
        EvaluationContext Context = new();
        Context.Write(INT_OPERAND, value);
        return RunForDecimal(FROM_INT, Context);
    }

    internal static int ToInt(TwoIntDecimal value) => RunForInt(TO_INT, Bind(value));

    /* Arithmetic. */
    internal static TwoIntDecimal Negate(TwoIntDecimal value) => RunForDecimal(NEGATE, Bind(value));

    internal static TwoIntDecimal Add(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForDecimal(ADD, Bind(first, second));

    internal static TwoIntDecimal Subtract(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForDecimal(SUBTRACT, Bind(first, second));

    internal static TwoIntDecimal Multiply(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForDecimal(MULTIPLY, Bind(first, second));

    internal static TwoIntDecimal Divide(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForDecimal(DIVIDE, Bind(first, second));

    internal static TwoIntDecimal Remainder(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForDecimal(REMAINDER, Bind(first, second));

    internal static TwoIntDecimal SquareRoot(TwoIntDecimal value) => RunForDecimal(SQUARE_ROOT, Bind(value));

    /* The functions which approximate. */
    internal static TwoIntDecimal CubeRoot(TwoIntDecimal value) => RunForDecimal(CUBE_ROOT, Bind(value));

    internal static TwoIntDecimal RootN(TwoIntDecimal value, int degree) =>
        RunForDecimal(ROOT_N, Bind(value, degree));

    internal static TwoIntDecimal Pow(TwoIntDecimal value, TwoIntDecimal power) =>
        RunForDecimal(POW, Bind(value, power));

    internal static TwoIntDecimal Exp10(TwoIntDecimal power) => RunForDecimal(EXP10, Bind(power));

    internal static TwoIntDecimal Exp(TwoIntDecimal power) => RunForDecimal(EXP, Bind(power));

    internal static TwoIntDecimal Log10(TwoIntDecimal value) => RunForDecimal(LOG10, Bind(value));

    internal static TwoIntDecimal Log(TwoIntDecimal value) => RunForDecimal(LOG, Bind(value));

    internal static TwoIntDecimal Log2(TwoIntDecimal value) => RunForDecimal(LOG2, Bind(value));

    internal static TwoIntDecimal Log(TwoIntDecimal value, TwoIntDecimal numberBase) =>
        RunForDecimal(LOG_WITH_BASE, Bind(value, numberBase));

    internal static TwoIntDecimal Sin(TwoIntDecimal radians) => RunForDecimal(SINE, Bind(radians));

    internal static TwoIntDecimal Cos(TwoIntDecimal radians) => RunForDecimal(COSINE, Bind(radians));

    internal static TwoIntDecimal Tan(TwoIntDecimal radians) => RunForDecimal(TANGENT, Bind(radians));

    internal static TwoIntDecimal Asin(TwoIntDecimal value) => RunForDecimal(ARC_SINE, Bind(value));

    internal static TwoIntDecimal Acos(TwoIntDecimal value) => RunForDecimal(ARC_COSINE, Bind(value));

    internal static TwoIntDecimal Atan(TwoIntDecimal value) => RunForDecimal(ARC_TANGENT, Bind(value));

    internal static TwoIntDecimal Atan2(TwoIntDecimal y, TwoIntDecimal x) =>
        RunForDecimal(POINT_ARC_TANGENT, Bind(y, x));

    internal static TwoIntDecimal Sinh(TwoIntDecimal value) => RunForDecimal(HYPERBOLIC_SINE, Bind(value));

    internal static TwoIntDecimal Cosh(TwoIntDecimal value) => RunForDecimal(HYPERBOLIC_COSINE, Bind(value));

    internal static TwoIntDecimal Tanh(TwoIntDecimal value) => RunForDecimal(HYPERBOLIC_TANGENT, Bind(value));

    /* Rounding. */
    internal static TwoIntDecimal Round(TwoIntDecimal value, DecimalRoundingMode mode)
    {
        ProviderProgram Program = mode switch
        {
            DecimalRoundingMode.TowardsZero => TRUNCATE,
            DecimalRoundingMode.Down => FLOOR,
            DecimalRoundingMode.Up => CEILING,
            DecimalRoundingMode.HalfAwayFromZero => ROUND,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), $"{mode} is not a rounding mode.")
        };
        return RunForDecimal(Program, Bind(value));
    }

    internal static TwoIntDecimal RoundToDecimals(TwoIntDecimal value, int decimals) =>
        RunForDecimal(ROUND_TO_DECIMALS, Bind(value, decimals));

    /* Comparison. */
    internal static int Compare(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForInt(COMPARE, Bind(first, second));

    internal static bool AreEqual(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForBoolean(EQUAL, Bind(first, second));

    internal static bool IsLessThan(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForBoolean(LESS_THAN, Bind(first, second));

    internal static bool IsLessThanOrEqual(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForBoolean(LESS_THAN_OR_EQUAL, Bind(first, second));

    internal static bool IsGreaterThan(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForBoolean(GREATER_THAN, Bind(first, second));

    internal static bool IsGreaterThanOrEqual(TwoIntDecimal first, TwoIntDecimal second) =>
        RunForBoolean(GREATER_THAN_OR_EQUAL, Bind(first, second));


    // Private static methods.
    private static ProviderProgram BuildIntProgram(string name, IntProvider value) =>
        new(name, new[] { Assign(INT_RESULT, value) });

    private static EvaluationContext Bind(TwoIntDecimal first)
    {
        EvaluationContext Context = new();
        Context.Write(FIRST.Mantissa, first.Mantissa);
        Context.Write(FIRST.Exponent, first.Exponent);
        return Context;
    }

    private static EvaluationContext Bind(TwoIntDecimal first, TwoIntDecimal second)
    {
        EvaluationContext Context = Bind(first);
        Context.Write(SECOND.Mantissa, second.Mantissa);
        Context.Write(SECOND.Exponent, second.Exponent);
        return Context;
    }

    private static EvaluationContext Bind(TwoIntDecimal first, int intOperand)
    {
        EvaluationContext Context = Bind(first);
        Context.Write(INT_OPERAND, intOperand);
        return Context;
    }

    private static TwoIntDecimal RunForDecimal(ProviderProgram program, EvaluationContext context)
    {
        program.Run(context);
        return TwoIntDecimal.FromEncoding(context.Read(RESULT.Mantissa), context.Read(RESULT.Exponent));
    }

    private static int RunForInt(ProviderProgram program, EvaluationContext context)
    {
        program.Run(context);
        return context.Read(INT_RESULT);
    }

    private static bool RunForBoolean(ProviderProgram program, EvaluationContext context) =>
        RunForInt(program, context) == 1;
}
