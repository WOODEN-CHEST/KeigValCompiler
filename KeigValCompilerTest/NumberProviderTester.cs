using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompilerTest;

/* Checks the number provider model against what Java 26.3's providers do, as read from the game's code: each
 * node's result on chosen operands, where it throws, which way it truncates, the long that "add" and "mul" work
 * in and the wrap of the latter, that a conditional evaluates one branch, that predicates stop early and read a
 * failing provider as 0, how floats round, how programs run and refuse broken ones, how tables are looked up,
 * the exact text of providers, commands and table files, and where the files go. Two of the commands are the
 * ones the research report quotes. The providers and table files among the expected texts were decoded by the
 * game's own codec, run in a plain JVM, the lookups resolved against a registry of the table
 * files, and the commands' arguments were first read by the game's own grammar for them, which reads a bare
 * number or identifier as a reference to a file. The file paths follow the game's own data, which keeps int
 * and float providers in those directories. */
internal class NumberProviderTester : ICodeTester
{
    // Static fields.
    private const int MAX = int.MaxValue;
    private const int MIN = int.MinValue;

    /* 1/3 and the square root of 2 rounded to floats, as bits. */
    private const int ONE_THIRD_BITS = 0x3EAAAAAB;
    private const int SQUARE_ROOT_OF_TWO_BITS = 0x3FB504F3;

    private static readonly TestProviderNames NAMES = new();


    // Fields.
    public string Name => "Number providers";


    // Private static methods.
    /* Checks. */
    /* An int provider's value, reached without an error swallowed on the way. */
    private static FailedTestResult? CheckInt(string testName, IntProvider provider, int expected)
    {
        EvaluationContext Context = new();
        try
        {
            int Actual = provider.Evaluate(Context);
            if (Actual != expected)
            {
                return new(testName, $"gave {Actual}, not {expected}");
            }
        }
        catch (ProviderFailureException Failure)
        {
            return new(testName, $"failed: {Failure.Message}");
        }
        return CheckNothingSwallowed(testName, Context);
    }

    private static FailedTestResult? CheckIntFails(string testName, IntProvider provider)
    {
        try
        {
            int Actual = provider.Evaluate(new EvaluationContext());
            return new(testName, $"gave {Actual}, where the game fails");
        }
        catch (ProviderFailureException)
        {
            return null;
        }
    }

    /* A float provider's value, bit for bit, so that a zero's sign counts and any NaN matches a NaN. */
    private static FailedTestResult? CheckFloat(string testName, FloatProvider provider, float expected)
    {
        float Actual = provider.Evaluate(new EvaluationContext());
        bool IsSame = (float.IsNaN(Actual) && float.IsNaN(expected))
            || (BitConverter.SingleToInt32Bits(Actual) == BitConverter.SingleToInt32Bits(expected));
        return IsSame ? null : new(testName, $"gave {Actual:R}, not {expected:R}");
    }

    private static FailedTestResult? CheckPredicate(string testName, ProviderPredicate predicate, bool expected,
        int expectedSwallowedCount)
    {
        EvaluationContext Context = new();
        bool Actual = predicate.Test(Context);
        if (Actual != expected)
        {
            return new(testName, $"gave {Actual}, not {expected}");
        }
        if (Context.SwallowedErrorCount != expectedSwallowedCount)
        {
            return new(testName,
                $"swallowed {Context.SwallowedErrorCount} errors, not {expectedSwallowedCount}");
        }
        return null;
    }

    /* How many nodes an evaluation went through, which shows which ones it skipped. */
    private static FailedTestResult? CheckNodeCount(string testName, IntProvider provider, long expected)
    {
        EvaluationContext Context = new();
        provider.Evaluate(Context);
        return (Context.NodeCount == expected) ? null
            : new(testName, $"evaluated {Context.NodeCount} nodes, not {expected}");
    }

    private static FailedTestResult? CheckText(string testName, string actual, string expected)
    {
        return (actual == expected) ? null
            : new(testName, string.Join(Environment.NewLine, "wrote", actual, "not", expected));
    }

    private static FailedTestResult? CheckNothingSwallowed(string testName, EvaluationContext context)
    {
        return (context.SwallowedErrorCount == 0) ? null
            : new(testName, $"swallowed an error: {context.FirstSwallowedError}");
    }

    /* A program which has to be refused as broken. */
    private static FailedTestResult? CheckProgramRefused(string testName, ProviderProgram program)
    {
        try
        {
            program.Run(new EvaluationContext());
            return new(testName, "ran to the end");
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /* A table whose identifier names no file the game would read, or one outside its directory. */
    private static FailedTestResult? CheckFilePathRefused(string testName, ProviderTable table)
    {
        try
        {
            return new(testName, $"wrote \"{table.ToFilePath(NAMES)}\"");
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /* A command whose argument cannot be written so that the game reads it as meant, which has to be refused
     * rather than written anyway. */
    private static FailedTestResult? CheckCommandRefused(string testName, AssignStep step)
    {
        try
        {
            return new(testName, $"wrote \"{step.ToCommand(NAMES)}\"");
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /* Groups. */
    private static IEnumerable<FailedTestResult?> CheckIntProviders()
    {
        /* The long accumulator: partial sums and products may leave int's range, results may not, and a product
         * past a long's range wraps, here 2^64 to 0. */
        yield return CheckInt("add sums in a long", Add(MAX, MAX, -MAX), MAX);
        yield return CheckIntFails("add fails outside int", Add(MAX, 1));
        yield return CheckIntFails("mul fails outside int", Mul(65_536, 65_536));
        yield return CheckInt("mul multiplies in a long", Mul(65_536, 65_536, 0), 0);
        yield return CheckInt("mul wraps past a long's range", Mul(65_536, 65_536, 65_536, 65_536, 3), 0);
        yield return CheckInt("avg divides the long sum", Avg(MAX, MAX), MAX);
        yield return CheckInt("avg truncates towards zero", Avg(-7, 0), -3);
        yield return CheckInt("min", Min(3, -5, 7), -5);
        yield return CheckInt("max", Max(3, -5, 7), 7);

        yield return CheckIntFails("sub fails outside int", Sub(MIN, 1));
        yield return CheckInt("sub reaches MIN_VALUE", Sub(-1, MAX), MIN);
        yield return CheckInt("div truncates towards zero", Div(-7, 2), -3);
        yield return CheckInt("div wraps MIN_VALUE / -1", Div(MIN, -1), MIN);
        yield return CheckInt("div by -1 negates", Div(7, -1), -7);
        yield return CheckIntFails("div fails for a zero divisor", Div(5, 0));
        yield return CheckInt("mod takes the dividend's sign", Mod(-7, 2), -1);
        yield return CheckInt("mod ignores the divisor's sign", Mod(7, -2), 1);
        yield return CheckInt("mod of MIN_VALUE by -1", Mod(MIN, -1), 0);
        yield return CheckIntFails("mod fails for a zero divisor", Mod(5, 0));
        yield return CheckInt("floor_div floors", FloorDiv(-7, 2), -4);
        yield return CheckInt("floor_div floors a negative divisor", FloorDiv(7, -2), -4);
        yield return CheckInt("floor_div of an exact quotient", FloorDiv(-8, 2), -4);
        yield return CheckIntFails("floor_div fails for MIN_VALUE / -1", FloorDiv(MIN, -1));
        yield return CheckIntFails("floor_div fails for a zero divisor", FloorDiv(5, 0));
        yield return CheckInt("floor_mod takes the divisor's sign", FloorMod(-7, 2), 1);
        yield return CheckInt("floor_mod takes a negative divisor's sign", FloorMod(7, -2), -1);
        yield return CheckInt("floor_mod of MIN_VALUE by -1", FloorMod(MIN, -1), 0);
        yield return CheckIntFails("floor_mod fails for a zero divisor", FloorMod(5, 0));

        yield return CheckInt("pow", Pow(10, 9), 1_000_000_000);
        yield return CheckIntFails("pow fails outside int", Pow(10, 10));
        yield return CheckInt("pow reaches MIN_VALUE", Pow(-2, 31), MIN);
        yield return CheckIntFails("pow fails at 2^31", Pow(2, 31));
        yield return CheckIntFails("pow fails for 0^0", Pow(0, 0));
        yield return CheckInt("pow of zero", Pow(0, 5), 0);
        yield return CheckInt("pow to the power of zero", Pow(-5, 0), 1);
        yield return CheckIntFails("pow fails for a negative exponent", Pow(2, -1));
        yield return CheckIntFails("pow fails for a negative exponent of one", Pow(1, -1));
        yield return CheckInt("pow of one", Pow(1, MAX), 1);
        yield return CheckInt("pow of minus one to an odd power", Pow(-1, MAX), -1);

        yield return CheckInt("negate", Negate(-5), 5);
        yield return CheckIntFails("negate fails for MIN_VALUE", Negate(MIN));
        yield return CheckInt("abs", Abs(-5), 5);
        yield return CheckIntFails("abs fails for MIN_VALUE", Abs(MIN));

        yield return CheckInt("from_float truncates towards zero", FromFloat(-2.9f), -2);
        yield return CheckInt("from_float truncates a positive float", FromFloat(2.9f), 2);
        yield return CheckInt("from_float reaches MIN_VALUE", FromFloat(-2_147_483_648f), MIN);
        yield return CheckInt("from_float of the float below 2^31", FromFloat(2_147_483_520f), 2_147_483_520);
        yield return CheckIntFails("from_float fails at 2^31", FromFloat(2_147_483_648f));
        yield return CheckIntFails("from_float fails below MIN_VALUE", FromFloat(-2_147_483_904f));
        yield return CheckIntFails("from_float fails for NaN", FromFloat(FloatDiv(0f, 0f)));
        yield return CheckIntFails("from_float fails for an infinity", FromFloat(FloatDiv(1f, 0f)));

        /* Only the branch chosen is evaluated, so the other may fail. */
        yield return CheckInt("conditional skips the false branch", If(IsAtLeast(1, 0), 1, Div(1, 0)), 1);
        yield return CheckInt("conditional skips the true branch", If(IsAtLeast(0, 1), Div(1, 0), 2), 2);
        yield return CheckNodeCount("conditional evaluates one branch", If(IsAtLeast(1, 0), 1, Add(2, 3)), 5);
    }

    private static IEnumerable<FailedTestResult?> CheckFloatProviders()
    {
        /* 2^24 + 1 and 2^24 + 3 lie halfway between two floats, and round to the even one. */
        yield return CheckFloat("from_int rounds to even, down", FromInt(16_777_217), 16_777_216f);
        yield return CheckFloat("from_int rounds to even, up", FromInt(16_777_219), 16_777_220f);
        /* Each partial sum is rounded, so the order matters. */
        yield return CheckFloat("add rounds each partial sum", FloatAdd(16_777_216f, 1f, 1f), 16_777_216f);
        yield return CheckFloat("add of the small ones first", FloatAdd(1f, 1f, 16_777_216f), 16_777_218f);
        /* A constant cannot be a negative zero, but a product can. */
        yield return CheckFloat("mul keeps a zero's sign", FloatMul(-1f, 0f), -0f);
        yield return CheckFloat("add starts from a positive zero", FloatAdd(FloatMul(-1f, 0f)), 0f);
        yield return CheckFloat("mul rounds to even", FloatMul(4_097f, 4_097f), 16_785_408f);
        yield return CheckFloat("mul rounds each partial product, from the left", FloatMul(3f, 0.1f, 1.3f),
            0.39000002f);
        yield return CheckFloat("sub rounds", FloatSub(16_777_216f, -1f), 16_777_216f);
        yield return CheckFloat("div rounds", FloatDiv(1f, 3f), BitConverter.Int32BitsToSingle(ONE_THIRD_BITS));
        yield return CheckFloat("div by zero is an infinity", FloatDiv(-1f, 0f), float.NegativeInfinity);
        yield return CheckFloat("sqrt rounds", FloatSqrt(2f),
            BitConverter.Int32BitsToSingle(SQUARE_ROOT_OF_TWO_BITS));
        yield return CheckFloat("sqrt of a negative is NaN", FloatSqrt(-1f), float.NaN);
        yield return CheckFloat("floor", FloatFloor(-2.5f), -3f);
        yield return CheckFloat("truncate towards zero", FloatTruncate(-2.5f), -2f);
        yield return CheckFloat("truncate a positive float", FloatTruncate(2.5f), 2f);
        yield return CheckFloat("conditional on floats", FloatIf(IsAtLeast(0, 1), 1f, 2f), 2f);
    }

    private static IEnumerable<FailedTestResult?> CheckPredicates()
    {
        yield return CheckPredicate("bounds are inclusive", IsBetween(5, 5, 5), true, 0);
        yield return CheckPredicate("below the minimum", IsBetween(5, 6, 10), false, 0);
        yield return CheckPredicate("above the maximum", IsBetween(5, 0, 4), false, 0);
        yield return CheckPredicate("a bound is a provider", IsAtLeast(5, Add(2, 3)), true, 0);
        /* A failing value or bound is read as 0, and recorded. */
        yield return CheckPredicate("a failing value reads 0", IsAtLeast(Div(1, 0), 0), true, 1);
        yield return CheckPredicate("a failing value reads 0, so fails a check", IsAtLeast(Div(1, 0), 1), false,
            1);
        yield return CheckPredicate("a failing minimum reads 0", IsAtLeast(5, Div(1, 0)), true, 1);
        /* The maximum is only evaluated once the minimum passes. */
        yield return CheckPredicate("the maximum is skipped", IsBetween(5, 6, Div(1, 0)), false, 0);
        yield return CheckPredicate("a failing maximum reads 0", IsBetween(5, 0, Div(1, 0)), false, 1);
        yield return CheckPredicate("inverted", Not(IsAtLeast(1, 0)), false, 0);
        /* Composites stop at the first term which decides them. */
        yield return CheckPredicate("all_of stops at a false term",
            AllOf(IsAtLeast(0, 1), IsAtLeast(Div(1, 0), 0)), false, 0);
        yield return CheckPredicate("all_of tests every true term",
            AllOf(IsAtLeast(1, 0), IsAtLeast(Div(1, 0), 0)), true, 1);
        yield return CheckPredicate("any_of stops at a true term",
            AnyOf(IsAtLeast(1, 0), IsAtLeast(Div(1, 0), 0)), true, 0);
        yield return CheckPredicate("any_of with no true term", AnyOf(IsAtLeast(0, 1), IsAtLeast(0, 2)), false,
            0);
    }

    private static IEnumerable<FailedTestResult?> CheckPrograms()
    {
        Register Value = new("x");
        Register Index = new("i");
        Register Total = new("s");

        ProviderProgram Increment = new("increment", new[]
        {
            Assign(Value, 5),
            Assign(Value, Add(Score(Value), 1))
        });
        EvaluationContext IncrementContext = new();
        Increment.Run(IncrementContext);
        yield return (IncrementContext.Read(Value) == 6) ? null
            : new("an assignment reads the old value", $"gave {IncrementContext.Read(Value)}, not 6");

        /* 0 + 1 + ... + 9: the condition is tested eleven times, and the ten runs of the body assign twice
         * each, after the two assignments before the loop. */
        ProviderProgram Body = new("body", new[]
        {
            Assign(Total, Add(Score(Total), Score(Index))),
            Assign(Index, Add(Score(Index), 1))
        });
        ProviderProgram Sum = new("sum", new[]
        {
            Assign(Index, 0),
            Assign(Total, 0),
            Loop(IsBelow(Score(Index), 10), Body)
        });
        EvaluationContext SumContext = new();
        Sum.Run(SumContext);
        yield return ((SumContext.Read(Total) == 45) && (SumContext.CommandCount == 33)) ? null
            : new("a loop",
                $"summed {SumContext.Read(Total)} in {SumContext.CommandCount} commands, not 45 in 33");

        yield return CheckProgramRefused("a failing command is refused",
            new("failing", new[] { Assign(Value, Div(1, 0)) }));
        yield return CheckProgramRefused("a swallowed error is refused",
            new("swallowing", new[] { Assign(Value, If(IsAtLeast(Div(1, 0), 0), 1, 2)) }));
        yield return CheckProgramRefused("a swallowed error in a loop's condition is refused",
            new("swallowing loop", new[] { Assign(Value, 0), Loop(IsAtLeast(Div(1, 0), 1), Increment) }));
        yield return CheckProgramRefused("reading an unset register is refused",
            new("unset", new[] { Assign(Value, Score(Index)) }));
        yield return CheckProgramRefused("an endless loop is refused",
            new("endless", new[] { Assign(Value, 0), Loop(IsAtLeast(Score(Value), 0), Increment) }));
    }

    /* A lookup reads the entry the tree in the table's file reaches, clamped to the table, and counts the nodes
     * the tree evaluates. */
    private static IEnumerable<FailedTestResult?> CheckTables()
    {
        Register Index = new("i");
        IntTable Squares = new("squares", Index, new[] { 0, 1, 4, 9, 16 });
        FloatTable Halves = new("halves", Index, new[] { 0.5f, 1.5f, 2.5f });
        List<string> Mismatches = new();
        for (int IndexValue = -2; IndexValue <= 6; IndexValue++)
        {
            EvaluationContext LookupContext = new();
            LookupContext.Write(Index, IndexValue);
            EvaluationContext TreeContext = new();
            TreeContext.Write(Index, IndexValue);
            int Looked = Lookup(Squares).Evaluate(LookupContext);
            int FromTree = Squares.BuildTree().Evaluate(TreeContext);
            int Expected = Squares.Entries[Math.Clamp(IndexValue, 0, Squares.Count - 1)];
            if ((Looked != Expected) || (FromTree != Expected)
                || (LookupContext.NodeCount != TreeContext.NodeCount))
            {
                Mismatches.Add($"at {IndexValue}: looked up {Looked} in {LookupContext.NodeCount} nodes, the "
                    + $"tree gave {FromTree} in {TreeContext.NodeCount}, not {Expected}");
            }

            float FloatLooked = FloatLookup(Halves).Evaluate(LookupContext);
            float FloatFromTree = Halves.BuildTree().Evaluate(TreeContext);
            float FloatExpected = Halves.Entries[Math.Clamp(IndexValue, 0, Halves.Count - 1)];
            if ((FloatLooked != FloatExpected) || (FloatFromTree != FloatExpected))
            {
                Mismatches.Add($"at {IndexValue}: looked up {FloatLooked}, the tree gave {FloatFromTree}, not "
                    + FloatExpected);
            }
        }
        yield return (Mismatches.Count == 0) ? null
            : new("table lookups", string.Join(Environment.NewLine, Mismatches));

        /* A table holds a negative zero as zero, as its file's constants do, which a lookup has to agree
         * with. */
        FloatTable Zeros = new("zeros", Index, new[] { -0f, 1f });
        EvaluationContext ZeroContext = new();
        ZeroContext.Write(Index, 0);
        float ZeroLooked = FloatLookup(Zeros).Evaluate(ZeroContext);
        yield return (BitConverter.SingleToInt32Bits(ZeroLooked) == 0) ? null
            : new("a table holds no negative zero", $"looked up {ZeroLooked:R} with the bits "
                + $"{BitConverter.SingleToInt32Bits(ZeroLooked):x8}");
    }

    private static IEnumerable<FailedTestResult?> CheckTexts()
    {
        Register High = new("t.hi");
        Register Guard = new("t.g");
        Register Rounded = new("t.mr");
        Register Remainder = new("t.r1");
        Register Divisor = new("b.m");
        Register Quotient = new("t.q2");
        Register Index = new("i");

        yield return CheckText("a score", Score(High).ToText(ProviderTextFormat.Snbt, NAMES),
            "{type:score,target:{type:fixed,name:\"t.hi\"},score:kgvl}");

        /* The rounding step of Multiply and the second quotient estimate of Divide, as the report quotes them
         * with the key corrected. */
        IntProvider Hi = Score(High);
        IntProvider G = Score(Guard);
        AssignStep Rounding = new(Rounded, If(IsAtLeast(Hi, 100_000_000), Add(Hi, OneIf(IsAtLeast(G, 500))),
            Add(Mul(Hi, 10), Div(G, 100), OneIf(IsAtLeast(Mod(G, 100), 50)))));
        yield return CheckText("Multiply's rounding command", Rounding.ToCommand(NAMES),
            "execute store result score t.mr kgvl run compute default integer {type:conditional,"
            + "condition:{type:int_value_check,value:{type:score,target:{type:fixed,name:\"t.hi\"},score:kgvl},"
            + "test:{min:100000000}},on_true:{type:add,inputs:[{type:score,target:{type:fixed,name:\"t.hi\"},"
            + "score:kgvl},{type:conditional,condition:{type:int_value_check,value:{type:score,"
            + "target:{type:fixed,name:\"t.g\"},score:kgvl},test:{min:500}},on_true:1,on_false:0}]},"
            + "on_false:{type:add,inputs:[{type:mul,inputs:[{type:score,target:{type:fixed,name:\"t.hi\"},"
            + "score:kgvl},10]},{type:div,left:{type:score,target:{type:fixed,name:\"t.g\"},score:kgvl},"
            + "right:100},{type:conditional,condition:{type:int_value_check,value:{type:mod,left:{type:score,"
            + "target:{type:fixed,name:\"t.g\"},score:kgvl},right:100},test:{min:50}},on_true:1,"
            + "on_false:0}]}}");

        IntProvider DivisorMagnitude = Abs(Score(Divisor));
        AssignStep Estimate = new(Quotient, Max(FromFloat(FloatSub(FloatDiv(
            FloatMul(FromInt(Score(Remainder)), 1000f),
            FromInt(If(IsBelow(DivisorMagnitude, 100_000_000), 100_000_000, DivisorMagnitude))), 0.3f)), 0));
        yield return CheckText("Divide's second quotient estimate", Estimate.ToCommand(NAMES),
            "execute store result score t.q2 kgvl run compute default integer {type:max,"
            + "inputs:[{type:from_float,input:{type:sub,left:{type:div,left:{type:mul,inputs:[{type:from_int,"
            + "input:{type:score,target:{type:fixed,name:\"t.r1\"},score:kgvl}},1000.0f]},right:{type:from_int,"
            + "input:{type:conditional,condition:{type:int_value_check,value:{type:abs,input:{type:score,"
            + "target:{type:fixed,name:\"b.m\"},score:kgvl}},test:{max:99999999}},on_true:100000000,"
            + "on_false:{type:abs,input:{type:score,target:{type:fixed,name:\"b.m\"},score:kgvl}}}}},"
            + "right:0.3f}},0]}");

        yield return CheckText("the other providers", AllOf(Not(IsEqual(Pow(10, Sub(1, 2)), Negate(3))),
            IsAtMost(Avg(FloorDiv(1, 2), FloorMod(3, 4), Min(5), Max(6)), 7))
            .ToText(ProviderTextFormat.Snbt, NAMES),
            "{type:all_of,terms:[{type:inverted,term:{type:int_value_check,value:{type:pow,base:10,"
            + "exponent:{type:sub,left:1,right:2}},test:{min:{type:negate,input:3},max:{type:negate,"
            + "input:3}}}},{type:int_value_check,value:{type:avg,inputs:[{type:floor_div,left:1,right:2},"
            + "{type:floor_mod,left:3,right:4},{type:min,inputs:[5]},{type:max,inputs:[6]}]},test:{max:7}}]}");
        yield return CheckText("float providers", FromFloat(FloatAdd(FloatSqrt(FloatFloor(-1.5f)),
            FloatTruncate(FloatIf(AnyOf(IsAtLeast(1, 0)), 0f, 2f)))).ToText(ProviderTextFormat.Snbt, NAMES),
            "{type:from_float,input:{type:add,inputs:[{type:sqrt,input:{type:floor,input:-1.5f}},"
            + "{type:truncate,input:{type:conditional,condition:{type:any_of,terms:[{type:int_value_check,"
            + "value:1,test:{min:0}}]},on_true:0.0f,on_false:2.0f}}]}}");

        /* Floats in positional notation, never with an exponent. */
        yield return CheckText("a large float", FromFloat(1e9f).ToText(ProviderTextFormat.Snbt, NAMES),
            "{type:from_float,input:1000000000.0f}");
        yield return CheckText("a small float", FromFloat(1.5e-10f).ToText(ProviderTextFormat.Snbt, NAMES),
            "{type:from_float,input:0.00000000015f}");
        /* SNBT would read "-0.0f" as zero anyway, so a constant holds no negative zero. */
        yield return CheckText("a negative zero", FromFloat(-0f).ToText(ProviderTextFormat.Snbt, NAMES),
            "{type:from_float,input:0.0f}");
        yield return CheckText("a float in JSON", FromFloat(1e9f).ToText(ProviderTextFormat.Json, NAMES),
            "{\"type\":\"from_float\",\"input\":1000000000.0}");

        /* Text is quoted where it has to be. */
        ProviderWriter Writer = new(ProviderTextFormat.Snbt, NAMES);
        Writer.BeginList();
        Writer.WriteText("kgvl.a_B-1+");
        Writer.WriteText("true");
        Writer.WriteText("1a");
        Writer.WriteText("a:b");
        Writer.WriteQuotedText("say \"hi\" \\");
        Writer.EndList();
        yield return CheckText("quoting", Writer.ToString(),
            "[kgvl.a_B-1+,\"true\",\"1a\",\"a:b\",\"say \\\"hi\\\" \\\\\"]");

        /* A table's file, and a lookup, which refers to the file. */
        IntTable Table = new("pair", Index, new[] { 10, 20 });
        yield return CheckText("a table's file", Table.ToFileText(NAMES),
            "{\"type\":\"conditional\",\"condition\":{\"type\":\"int_value_check\","
            + "\"value\":{\"type\":\"score\",\"target\":{\"type\":\"fixed\",\"name\":\"i\"},"
            + "\"score\":\"kgvl\"},\"test\":{\"min\":1}},\"on_true\":20,\"on_false\":10}");
        FloatTable FloatEntries = new("floats", Index, new[] { 0.5f, 1.5e-10f });
        yield return CheckText("a float table's file", FloatEntries.ToFileText(NAMES),
            "{\"type\":\"conditional\",\"condition\":{\"type\":\"int_value_check\","
            + "\"value\":{\"type\":\"score\",\"target\":{\"type\":\"fixed\",\"name\":\"i\"},"
            + "\"score\":\"kgvl\"},\"test\":{\"min\":1}},\"on_true\":0.00000000015,\"on_false\":0.5}");
        yield return CheckText("a lookup", Add(Lookup(Table), 1).ToText(ProviderTextFormat.Snbt, NAMES),
            "{type:add,inputs:[\"test:pair\",1]}");

        /* Where the files go, in the directories the game's own data keeps int and float providers in. */
        yield return CheckText("a table's file path", Table.ToFilePath(NAMES),
            "data/test/context_int_provider/pair.json");
        yield return CheckText("a float table's file path", FloatEntries.ToFilePath(NAMES),
            "data/test/context_float_provider/floats.json");
        yield return CheckText("a file path in a directory",
            new IntTable("tables/pair", Index, new[] { 1 }).ToFilePath(NAMES),
            "data/test/context_int_provider/tables/pair.json");
        yield return CheckFilePathRefused("a file path out of its directory is refused",
            new IntTable("../pair", Index, new[] { 1 }));
        yield return CheckFilePathRefused("an identifier the game would not read is refused",
            new IntTable("Pair", Index, new[] { 1 }));

        /* A command's whole argument is read as a reference to a file when it could be an identifier, which a
         * plain number can be, so a constant there is an object with its type, and a lookup is the bare
         * reference, which a quoted one would not be. */
        Register Target = new("x");
        yield return CheckText("a constant as a command's argument",
            new AssignStep(Target, -5).ToCommand(NAMES),
            "execute store result score x kgvl run compute default integer {type:constant,value:-5}");
        yield return CheckText("a lookup as a command's argument",
            new AssignStep(Target, Lookup(Table)).ToCommand(NAMES),
            "execute store result score x kgvl run compute default integer test:pair");
        yield return CheckCommandRefused("a reference which is no identifier is refused",
            new AssignStep(Target, Lookup(new IntTable("Pair", Index, new[] { 1 }))));
    }


    // Inherited methods.
    public TestResults Test()
    {
        FailedTestResult?[] Results = CheckIntProviders()
            .Concat(CheckFloatProviders())
            .Concat(CheckPredicates())
            .Concat(CheckPrograms())
            .Concat(CheckTables())
            .Concat(CheckTexts())
            .ToArray();
        return new(Results.Length, Results.OfType<FailedTestResult>().ToArray());
    }
}
