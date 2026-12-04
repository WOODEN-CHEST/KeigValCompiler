using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using KeigValCompiler.Datapack;
using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Naming;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Error;

namespace KeigValCompilerTest;

/* Checks the datapack model's commands and how they are named: the exact text of every kind of command, written
 * with TestDatapackNames' fixed names, nested commands, places in the storage, SNBT, messages reading scores and the
 * storage, and macro lines included; the lines a text too long for one "say" is cut into; that the model refuses
 * what the game would not read as meant; what each costs of the command quota, and the bound CommandQuotaBound gives
 * a call of a function; the files DatapackWriter writes for a model made here, with the names it gives registers,
 * keys of the storage and functions, an admin function's included, which a message names by the identifier
 * DatapackNames gives it, and the build's identifier, the start of the SHA-256 of the files the test expects, worked
 * out here; and what DatapackUses lists of that model, and of a message's parts. Every text expected here was read
 * by Java 26.3's own command dispatcher, as the game reads a function's file, with sample values put into each macro
 * line first. */
internal class DatapackCommandTester : ICodeTester
{
    // Static fields.
    private const string PROJECT_NAMESPACE = "abcd";
    private const string DESCRIPTION = "Test";
    private const string TEMPORARY_DIRECTORY_PREFIX = "kgvl-datapack-";
    private const string ALL_FILES_PATTERN = "*";
    private const char PATH_SEPARATOR = '/';
    private static readonly Version COMPILER_VERSION = new(1, 0, 0, 0);

    /* What a call of each function costs, as the tests of the commands' costs count it. */
    private const long FIB_COST = 100;
    private const long RESTORE_COST = 3;

    /* The build's identifier, as the writer's case writes it in its end function's file. */
    private const int BUILD_ID_LENGTH = 16;
    private const string END_FILE = "data/abcd_main/function/4.mcfunction";
    private static readonly Regex BUILD_ID_PATTERN = new("Stopped:\"([0-9a-f]{16})\"");

    private static readonly TestDatapackNames NAMES = new();

    /* What the commands refer to, which TestDatapackNames names as they are named here. */
    private static readonly Register FIB_N = new("n");
    private static readonly Register FIB_R = new("r");
    private static readonly Register FIB_T = new("t");
    private static readonly DatapackFunction FIB = new("fib");
    private static readonly DatapackFunction RESTORE = new("restore", true);
    private static readonly DatapackFunction RESUME = DatapackFunction.CreateAdmin("resume", "resume");
    private static readonly StorageKey STACK = StorageKey.CreateFixed("Stack");
    private static readonly StorageKey SAVED_LENGTH = StorageKey.CreateFixed("SavedMaxSequenceLength");
    private static readonly StorageKey STOPPED = StorageKey.CreateFixed("Stopped");
    private static readonly StorageKey STOPPED_BY = StorageKey.CreateFixed("StoppedBy");
    private static readonly StorageKey REGISTERS = StorageKey.CreateFixed("Registers");
    private static readonly StorageKey VALUE = StorageKey.CreateFixed("Value");
    private static readonly StorageKey KEY_A = StorageKey.CreateGenerated("a");
    private static readonly StorageKey KEY_B = StorageKey.CreateGenerated("b");

    /* The last frame on the stack. */
    private static readonly StoragePlace FRAME = new StoragePlace(STACK).Element(-1);


    // Fields.
    public string Name => "Datapack commands";


    // Internal static methods.
    /* Every kind of command, with the text it is written as. */
    internal static IEnumerable<(string TestName, DatapackCommand Command, string Expected)> GetCommandCases()
    {
        /* Scoreboards. */
        yield return ("objectives add", new ObjectiveAddCommand(FIB_N), "scoreboard objectives add n dummy");
        yield return ("objectives remove", new ObjectiveRemoveCommand(FIB_N), "scoreboard objectives remove n");
        yield return ("players set", new ScoreChangeCommand(ScoreChange.Set, FIB_N, int.MinValue),
            "scoreboard players set #kgvl n -2147483648");
        yield return ("players add", new ScoreChangeCommand(ScoreChange.Add, FIB_N, 0),
            "scoreboard players add #kgvl n 0");
        yield return ("players remove", new ScoreChangeCommand(ScoreChange.Remove, FIB_N, int.MaxValue),
            "scoreboard players remove #kgvl n 2147483647");
        (ScoreOperator Operator, string Symbol)[] Operators =
        {
            (ScoreOperator.Assign, "="), (ScoreOperator.Add, "+="), (ScoreOperator.Subtract, "-="),
            (ScoreOperator.Multiply, "*="), (ScoreOperator.FloorDivide, "/="), (ScoreOperator.FloorModulo, "%="),
            (ScoreOperator.Min, "<"), (ScoreOperator.Max, ">"), (ScoreOperator.Swap, "><")
        };
        foreach ((ScoreOperator Operator, string Symbol) in Operators)
        {
            yield return ($"operation {Symbol}", new ScoreOperationCommand(FIB_R, Operator, FIB_N),
                $"scoreboard players operation #kgvl r {Symbol} #kgvl n");
        }
        yield return ("players get", new ScoreGetCommand(FIB_N), "scoreboard players get #kgvl n");
        yield return ("players reset", new ScoreResetCommand(FIB_N), "scoreboard players reset #kgvl n");

        /* execute, and the ranges of scores. */
        yield return ("execute, return and get, three commands", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.AtMost(1)),
            new ReturnRunCommand(new ScoreGetCommand(FIB_N))),
            "execute if score #kgvl n matches ..1 run return run scoreboard players get #kgvl n");
        yield return ("unless, and a range of two bounds", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.Unless, FIB_N, ScoreRange.Between(0, 9)), new FunctionCommand(FIB)),
            "execute unless score #kgvl n matches 0..9 run function test:fib");
        yield return ("a range of one score", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.Exactly(5)), new ReturnValueCommand(1)),
            "execute if score #kgvl n matches 5 run return 1");
        yield return ("a range of one score, given both bounds", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.Between(7, 7)), new ReturnValueCommand(7)),
            "execute if score #kgvl n matches 7 run return 7");
        yield return ("a range with no top", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.AtLeast(2_147_483_643)),
            new ReturnFailCommand()),
            "execute if score #kgvl n matches 2147483643.. run return fail");
        yield return ("a range of negative scores", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.Between(int.MinValue, -1)),
            new ScoreChangeCommand(ScoreChange.Set, FIB_N, 0)),
            "execute if score #kgvl n matches -2147483648..-1 run scoreboard players set #kgvl n 0");
        (ScoreComparison Comparison, string Symbol)[] Comparisons =
        {
            (ScoreComparison.Less, "<"), (ScoreComparison.LessOrEqual, "<="), (ScoreComparison.Equal, "="),
            (ScoreComparison.GreaterOrEqual, ">="), (ScoreComparison.Greater, ">")
        };
        foreach ((ScoreComparison Comparison, string Symbol) in Comparisons)
        {
            yield return ($"comparison {Symbol}", new ExecuteCommand(
                new ScoreComparisonClause(ExecuteTest.If, FIB_R, Comparison, FIB_N), new ReturnValueCommand(1)),
                $"execute if score #kgvl r {Symbol} #kgvl n run return 1");
        }
        yield return ("a test of a score alone", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.AtLeast(1)), null),
            "execute if score #kgvl n matches 1..");
        yield return ("a comparison alone", new ExecuteCommand(
            new ScoreComparisonClause(ExecuteTest.Unless, FIB_R, ScoreComparison.Equal, FIB_N), null),
            "execute unless score #kgvl r = #kgvl n");
        yield return ("a test of a function, then of a score alone", new ExecuteCommand(new ExecuteClause[]
            {
                new FunctionConditionClause(ExecuteTest.If, FIB),
                new ScoreMatchesClause(ExecuteTest.If, FIB_R, ScoreRange.Exactly(1))
            }, null),
            "execute if function test:fib if score #kgvl r matches 1");
        yield return ("a branch which returns on some paths", new ExecuteCommand(new ExecuteClause[]
            {
                new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.AtLeast(1)),
                new FunctionConditionClause(ExecuteTest.If, FIB)
            }, new ReturnRunCommand(new ScoreGetCommand(FIB_R))),
            "execute if score #kgvl n matches 1.. if function test:fib run return run scoreboard players get #kgvl r");
        yield return ("unless function", new ExecuteCommand(new FunctionConditionClause(ExecuteTest.Unless, FIB),
            new ReturnValueCommand(0)),
            "execute unless function test:fib run return 0");
        yield return ("a call's result stored", new ExecuteCommand(new StoreScoreClause(StoreKind.Result, FIB_R),
            new FunctionCommand(FIB)),
            "execute store result score #kgvl r run function test:fib");
        yield return ("a call's success stored", new ExecuteCommand(new StoreScoreClause(StoreKind.Success, FIB_T),
            new FunctionCommand(FIB)),
            "execute store success score #kgvl t run function test:fib");
        yield return ("a score stored in a frame", new ExecuteCommand(
            new StoreStorageClause(StoreKind.Result, FRAME.Key(KEY_A), 1), new ScoreGetCommand(FIB_N)),
            "execute store result storage test:main Stack[-1].a int 1 run scoreboard players get #kgvl n");
        yield return ("a success stored in the storage, scaled", new ExecuteCommand(
            new StoreStorageClause(StoreKind.Success, new StoragePlace(REGISTERS).Key(KEY_B), 10),
            new DataGetCommand(FRAME.Key(KEY_A), null)),
            "execute store success storage test:main Registers.b int 10 run data get storage test:main Stack[-1].a");
        yield return ("the command limit saved", new ExecuteCommand(
            new StoreStorageClause(StoreKind.Result, new StoragePlace(SAVED_LENGTH), 1),
            new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null)),
            "execute store result storage test:main SavedMaxSequenceLength int 1 run gamerule "
            + "max_command_sequence_length");
        yield return ("a frame's value read back", new ExecuteCommand(new StoreScoreClause(StoreKind.Result, FIB_N),
            new DataGetCommand(FRAME.Key(KEY_A), null)),
            "execute store result score #kgvl n run data get storage test:main Stack[-1].a");
        yield return ("a test's success stored", new ExecuteCommand(new ExecuteClause[]
            {
                new StoreScoreClause(StoreKind.Success, FIB_T),
                new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.AtLeast(1))
            }, null),
            "execute store success score #kgvl t if score #kgvl n matches 1..");
        yield return ("the command limit saved unless it is", new ExecuteCommand(new ExecuteClause[]
            {
                new DataConditionClause(ExecuteTest.Unless, new StoragePlace(SAVED_LENGTH)),
                new StoreStorageClause(StoreKind.Result, new StoragePlace(SAVED_LENGTH), 1)
            }, new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null)),
            "execute unless data storage test:main SavedMaxSequenceLength store result storage test:main "
            + "SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length");
        yield return ("a match of the storage's root", new ExecuteCommand(
            new DataConditionClause(ExecuteTest.If, STOPPED, new NbtBuildId()), new ReturnValueCommand(0)),
            "execute if data storage test:main {Stopped:\"0123456789abcdef\"} run return 0");
        yield return ("a match of the root alone", new ExecuteCommand(
            new DataConditionClause(ExecuteTest.Unless, STOPPED_BY, new NbtString("kill")), null),
            "execute unless data storage test:main {StoppedBy:\"kill\"}");
        yield return ("a match of the root by a compound", new ExecuteCommand(
            new DataConditionClause(ExecuteTest.If, REGISTERS, new NbtCompound((KEY_A, new NbtInt(1)))),
            new ReturnValueCommand(1)),
            "execute if data storage test:main {Registers:{a:1}} run return 1");
        yield return ("a test of a place alone", new ExecuteCommand(
            new DataConditionClause(ExecuteTest.If, FRAME.Key(KEY_A)), null),
            "execute if data storage test:main Stack[-1].a");
        yield return ("an execute run by an execute", new ExecuteCommand(
            new ScoreMatchesClause(ExecuteTest.If, FIB_N, ScoreRange.Exactly(0)),
            new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.Unless, FIB_R, ScoreRange.Exactly(0)),
                new ReturnFailCommand())),
            "execute if score #kgvl n matches 0 run execute unless score #kgvl r matches 0 run return fail");

        /* return. */
        yield return ("return a value", new ReturnValueCommand(0), "return 0");
        yield return ("return a negative value", new ReturnValueCommand(int.MinValue), "return -2147483648");
        yield return ("return fail", new ReturnFailCommand(), "return fail");
        yield return ("a tail call", new ReturnRunCommand(new FunctionCommand(FIB)), "return run function test:fib");
        yield return ("an operation's result returned",
            new ReturnRunCommand(new ScoreOperationCommand(FIB_R, ScoreOperator.Add, FIB_T)),
            "return run scoreboard players operation #kgvl r += #kgvl t");

        /* function. */
        yield return ("a call", new FunctionCommand(FIB), "function test:fib");
        yield return ("a macro function's call, its arguments a frame", new FunctionCommand(RESTORE, FRAME),
            "function test:restore with storage test:main Stack[-1]");
        yield return ("a macro function's call, its arguments the storage", new FunctionCommand(RESTORE, null),
            "function test:restore with storage test:main");
        yield return ("an admin function's call", new FunctionCommand(RESUME), "function test_admin:resume");

        /* data, places in the storage and SNBT. */
        yield return ("a frame pushed", new DataModifyValueCommand(new StoragePlace(STACK),
            DataModification.Append, new NbtCompound()),
            "data modify storage test:main Stack append value {}");
        yield return ("the stack emptied", new DataModifyValueCommand(new StoragePlace(STACK),
            DataModification.Set, new NbtList()),
            "data modify storage test:main Stack set value []");
        yield return ("a list of compounds set", new DataModifyValueCommand(
            new StoragePlace(REGISTERS).Key(KEY_A), DataModification.Set,
            new NbtList(new NbtCompound((KEY_B, new NbtInt(-1))), new NbtCompound())),
            "data modify storage test:main Registers.a set value [{b:-1},{}]");
        yield return ("a compound set", new DataModifyValueCommand(FRAME, DataModification.Set,
            new NbtCompound((KEY_A, new NbtInt(1)), (VALUE, new NbtInt(-5)),
                (KEY_B, new NbtCompound((KEY_A, new NbtInt(int.MaxValue)))))),
            "data modify storage test:main Stack[-1] set value {a:1,Value:-5,b:{a:2147483647}}");
        yield return ("an int set", new DataModifyValueCommand(new StoragePlace(REGISTERS).Key(KEY_A),
            DataModification.Set, new NbtInt(5)),
            "data modify storage test:main Registers.a set value 5");
        yield return ("a tag copied", new DataModifyFromCommand(new StoragePlace(REGISTERS).Key(KEY_B),
            DataModification.Set, FRAME.Key(KEY_A)),
            "data modify storage test:main Registers.b set from storage test:main Stack[-1].a");
        yield return ("a copy appended", new DataModifyFromCommand(new StoragePlace(STACK),
            DataModification.Append, new StoragePlace(REGISTERS).Key(KEY_A)),
            "data modify storage test:main Stack append from storage test:main Registers.a");
        yield return ("a tag copied as text", new DataModifyStringCommand(new StoragePlace(REGISTERS).Key(KEY_B),
            DataModification.Set, FRAME.Key(KEY_A)),
            "data modify storage test:main Registers.b set string storage test:main Stack[-1].a");
        yield return ("text appended", new DataModifyStringCommand(new StoragePlace(KEY_A),
            DataModification.Append, FRAME.Key(KEY_A)),
            "data modify storage test:main a append string storage test:main Stack[-1].a");
        yield return ("a tag read", new DataGetCommand(FRAME.Key(KEY_A), null),
            "data get storage test:main Stack[-1].a");
        yield return ("a tag read, scaled", new DataGetCommand(new StoragePlace(REGISTERS).Key(KEY_A), 1000),
            "data get storage test:main Registers.a 1000");
        yield return ("a frame popped", new DataRemoveCommand(FRAME), "data remove storage test:main Stack[-1]");
        yield return ("a root removed", new DataRemoveCommand(new StoragePlace(STOPPED)),
            "data remove storage test:main Stopped");
        yield return ("a list's first element", new DataRemoveCommand(new StoragePlace(STACK).Element(0)),
            "data remove storage test:main Stack[0]");
        yield return ("a place below a generated root",
            new DataGetCommand(new StoragePlace(KEY_A).Key(KEY_B).Element(2).Key(VALUE), null),
            "data get storage test:main a.b[2].Value");

        yield return ("a string set", new DataModifyValueCommand(new StoragePlace(KEY_A), DataModification.Set,
            new NbtString("True")),
            "data modify storage test:main a set value \"True\"");
        yield return ("the build's identifier set", new DataModifyValueCommand(new StoragePlace(STOPPED),
            DataModification.Set, new NbtBuildId()),
            "data modify storage test:main Stopped set value \"0123456789abcdef\"");
        yield return ("a string holding a double quote set", new DataModifyValueCommand(new StoragePlace(KEY_A),
            DataModification.Set, new NbtString("say \"hi\" \\ there")),
            "data modify storage test:main a set value 'say \"hi\" \\\\ there'");

        /* Messages, their scores and storage read when the command runs. */
        yield return ("a message of plain text", new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS,
            TextComponentValue.PlainText("Hello")),
            "tellraw @a \"Hello\"");
        yield return ("a message reading a score", new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS,
            TextComponentValue.Join(TextComponentValue.PlainText("n = "), TextComponentValue.ScoreOf(FIB_N))),
            "tellraw @a [\"\",\"n = \",{score:{name:\"#kgvl\",objective:\"n\"}}]");
        yield return ("a score of a colour above the hotbar", new TitleActionBarCommand(
            CommandSyntax.SELECTOR_ALL_PLAYERS, TextComponentValue.ScoreOf(FIB_R) with
            {
                Style = TextStyle.None with { Color = new TextColorValue(0xFFAA00) }
            }),
            "title @a actionbar {score:{name:\"#kgvl\",objective:\"r\"},color:\"gold\"}");
        yield return ("a message reading the storage", new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS,
            TextComponentValue.Join(TextComponentValue.PlainText("is "),
                TextComponentValue.StoredAt(new StoragePlace(KEY_A)))),
            "tellraw @a [\"\",\"is \",{storage:\"test:main\",nbt:\"a\",interpret:true}]");
        yield return ("the build's identifier to the one running the command", new TellrawCommand(
            CommandSyntax.SELECTOR_SELF, TextComponentValue.Join(TextComponentValue.PlainText("build "),
                TextComponentValue.BuildId())),
            "tellraw @s [\"\",\"build \",\"0123456789abcdef\"]");
        yield return ("the build's identifier alone", new TellrawCommand(CommandSyntax.SELECTOR_SELF,
            TextComponentValue.BuildId()),
            "tellraw @s \"0123456789abcdef\"");
        yield return ("the build's identifier of a colour", new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS,
            TextComponentValue.BuildId() with
            {
                Style = TextStyle.None with { Color = new TextColorValue(0xFFAA00) }
            }),
            "tellraw @a {text:\"0123456789abcdef\",color:\"gold\"}");
        yield return ("a translation of a score and a place below a root", new TellrawCommand(
            CommandSyntax.SELECTOR_ALL_PLAYERS, TextComponentValue.Translatable("chat.type.text", new[]
            {
                TextComponentValue.ScoreOf(FIB_N),
                TextComponentValue.StoredAt(new StoragePlace(REGISTERS).Key(KEY_B))
            })),
            "tellraw @a {translate:\"chat.type.text\",with:[{score:{name:\"#kgvl\",objective:\"n\"}},"
            + "{storage:\"test:main\",nbt:\"Registers.b\",interpret:true}]}");

        /* gamerule, say and schedule. */
        yield return ("the command limit set",
            new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, 33_554_432),
            "gamerule max_command_sequence_length 33554432");
        yield return ("the command limit queried",
            new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null),
            "gamerule max_command_sequence_length");
        yield return ("the command limit set when it is saved", new ExecuteCommand(
            new DataConditionClause(ExecuteTest.If, new StoragePlace(SAVED_LENGTH)),
            new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, 24)),
            "execute if data storage test:main SavedMaxSequenceLength run gamerule max_command_sequence_length 24");
        yield return ("a message", new SayCommand("Fib(15) = 610, \"done\" (at last)"),
            "say Fib(15) = 610, \"done\" (at last)");
        yield return ("a message with an @ which starts no selector", new SayCommand("kgvl@Abc, 5 @ 6, and @"),
            "say kgvl@Abc, 5 @ 6, and @");
        yield return ("a message as long as the game reads", new SayCommand(new string('x', 256)),
            "say " + new string('x', 256));
        yield return ("a message naming an admin function",
            new SayCommand("Run \"function test_admin:resume\" to start it again."),
            "say Run \"function test_admin:resume\" to start it again.");
        yield return ("a message starting with a surrogate pair", new SayCommand("\U0001F600 and more"),
            "say \U0001F600 and more");
        yield return ("a function scheduled", new ScheduleFunctionCommand(FIB, 1),
            "schedule function test:fib 1t append");
        yield return ("an admin function scheduled", new ScheduleFunctionCommand(RESUME, 20),
            "schedule function test_admin:resume 20t append");
        yield return ("a schedule cleared", new ScheduleClearCommand(FIB), "schedule clear test:fib");

        /* Macro lines. */
        yield return ("a macro line", new MacroLineCommand(
            MacroLinePart.FromText("gamerule max_command_sequence_length "),
            MacroLinePart.FromArgument(SAVED_LENGTH)),
            "$gamerule max_command_sequence_length $(SavedMaxSequenceLength)");
        yield return ("a macro line of generated arguments", new MacroLineCommand(MacroLinePart.FromText("say Fib("),
            MacroLinePart.FromArgument(KEY_A), MacroLinePart.FromText(") = "), MacroLinePart.FromArgument(KEY_B)),
            "$say Fib($(a)) = $(b)");
        yield return ("a macro line with a $ of its own", new MacroLineCommand(MacroLinePart.FromText("say $"),
            MacroLinePart.FromArgument(KEY_A), MacroLinePart.FromText(" costs $5")),
            "$say $$(a) costs $5");
    }

    /* A model of a datapack which uses every kind of name the writer gives, the recursive Fib function of
     * control_flow.md included, and the files it is written as, by their paths in the datapack, each place of the
     * build's identifier holding BUILD_ID_PLACEHOLDER, as the files it is worked out from do. */
    internal static (DatapackModel Model, Dictionary<string, string> Files) CreateWriterCase()
    {
        Register Number = new("Fib.n");
        Register Result = new("Fib.r");
        Register Second = new("Fib.t");
        StorageKey Stack = StorageKey.CreateFixed("Stack");
        StorageKey OtherStack = StorageKey.CreateFixed("Stack");
        StorageKey SavedLength = StorageKey.CreateFixed("SavedMaxSequenceLength");
        StorageKey Stopped = StorageKey.CreateFixed("Stopped");
        StorageKey Slot = StorageKey.CreateGenerated("Fib's n");
        StorageKey Message = StorageKey.CreateGenerated("the result reported");
        StorageKey Report = StorageKey.CreateGenerated("the report's arguments");
        StoragePlace Frame = new StoragePlace(Stack).Element(-1);

        DatapackModel Model = new();
        DatapackFunction Start = new("start");
        DatapackFunction Fib = new("fib");
        DatapackFunction Restore = new("restore", true);
        DatapackFunction Reporter = new("report", true);
        DatapackFunction Resume = DatapackFunction.CreateAdmin("resume", "resume");
        DatapackFunction End = new("end");
        string ResumeName = DatapackNames.GetAdminFunction(PROJECT_NAMESPACE, Resume.AdminName!);
        Model.Functions.AddRange(new[] { Start, Fib, Restore, Reporter, Resume, End });
        Model.LoadFunctions.AddRange(new[] { Start, End });

        Start.Commands.AddRange(new DatapackCommand[]
        {
            new ObjectiveAddCommand(Number),
            new ObjectiveAddCommand(Result),
            new ObjectiveAddCommand(Second),
            new ExecuteCommand(new StoreStorageClause(StoreKind.Result, new StoragePlace(SavedLength), 1),
                new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null)),
            new ScoreChangeCommand(ScoreChange.Set, Number, 15),
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Result), new FunctionCommand(Fib))
        });
        Fib.Commands.AddRange(new DatapackCommand[]
        {
            new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.If, Number, ScoreRange.AtMost(1)),
                new ReturnRunCommand(new ScoreGetCommand(Number))),
            new DataModifyValueCommand(new StoragePlace(Stack), DataModification.Append, new NbtCompound()),
            new ExecuteCommand(new StoreStorageClause(StoreKind.Result, Frame.Key(Slot), 1),
                new ScoreGetCommand(Number)),
            new ScoreChangeCommand(ScoreChange.Remove, Number, 1),
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Result), new FunctionCommand(Fib)),
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Number),
                new DataGetCommand(Frame.Key(Slot), null)),
            new ExecuteCommand(new StoreStorageClause(StoreKind.Result, Frame.Key(Slot), 1),
                new ScoreGetCommand(Result)),
            new ScoreChangeCommand(ScoreChange.Remove, Number, 2),
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Second), new FunctionCommand(Fib)),
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Result),
                new DataGetCommand(Frame.Key(Slot), null)),
            new DataRemoveCommand(new StoragePlace(OtherStack).Element(-1)),
            new ReturnRunCommand(new ScoreOperationCommand(Result, ScoreOperator.Add, Second))
        });
        Restore.Commands.Add(new MacroLineCommand(MacroLinePart.FromText("gamerule max_command_sequence_length "),
            MacroLinePart.FromArgument(SavedLength)));
        Reporter.Commands.Add(new MacroLineCommand(MacroLinePart.FromText("say Fib's result is "),
            MacroLinePart.FromArgument(Message), MacroLinePart.FromText(".")));
        Resume.Commands.AddRange(new DatapackCommand[]
        {
            new DataRemoveCommand(new StoragePlace(Stopped)),
            new ScheduleFunctionCommand(Start, 1),
            new SayCommand("The datapack starts again."),
            new SayCommand($"Run \"function {ResumeName}\" to start it again."),
            new TellrawCommand(CommandSyntax.SELECTOR_SELF, TextComponentValue.Join(
                TextComponentValue.PlainText("Build "), TextComponentValue.BuildId()))
        });
        End.Commands.AddRange(new DatapackCommand[]
        {
            new ExecuteCommand(new DataConditionClause(ExecuteTest.If, Stopped, new NbtBuildId()),
                new ReturnValueCommand(0)),
            new DataModifyValueCommand(new StoragePlace(Report), DataModification.Set,
                new NbtCompound((Message, new NbtInt(0)))),
            new ExecuteCommand(new StoreStorageClause(StoreKind.Result, new StoragePlace(Report).Key(Message), 1),
                new ScoreGetCommand(Result)),
            new FunctionCommand(Reporter, new StoragePlace(Report)),
            new FunctionCommand(Restore, null),
            new DataRemoveCommand(new StoragePlace(Report)),
            new DataRemoveCommand(new StoragePlace(SavedLength)),
            new ObjectiveRemoveCommand(Number),
            new ObjectiveRemoveCommand(Result),
            new ObjectiveRemoveCommand(Second)
        });

        Dictionary<string, string> Files = new()
        {
            ["pack.mcmeta"] = "{\"pack\":{\"description\":\"Test\",\"min_format\":121,\"max_format\":121}}",
            ["kgvl-build.json"] = "{\"compiler_version\":\"1.0.0.0\"}",
            ["data/minecraft/tags/function/load.json"] = "{\"values\":[\"abcd_main:0\",\"abcd_main:4\"]}",
            ["data/abcd_main/function/0.mcfunction"] = string.Join("\n",
                "scoreboard objectives add kgvl.abcd_0 dummy",
                "scoreboard objectives add kgvl.abcd_1 dummy",
                "scoreboard objectives add kgvl.abcd_2 dummy",
                "execute store result storage abcd:main SavedMaxSequenceLength int 1 run gamerule "
                    + "max_command_sequence_length",
                "scoreboard players set #kgvl kgvl.abcd_0 15",
                "execute store result score #kgvl kgvl.abcd_1 run function abcd_main:1",
                ""),
            ["data/abcd_main/function/1.mcfunction"] = string.Join("\n",
                "execute if score #kgvl kgvl.abcd_0 matches ..1 run return run scoreboard players get #kgvl "
                    + "kgvl.abcd_0",
                "data modify storage abcd:main Stack append value {}",
                "execute store result storage abcd:main Stack[-1].0 int 1 run scoreboard players get #kgvl "
                    + "kgvl.abcd_0",
                "scoreboard players remove #kgvl kgvl.abcd_0 1",
                "execute store result score #kgvl kgvl.abcd_1 run function abcd_main:1",
                "execute store result score #kgvl kgvl.abcd_0 run data get storage abcd:main Stack[-1].0",
                "execute store result storage abcd:main Stack[-1].0 int 1 run scoreboard players get #kgvl "
                    + "kgvl.abcd_1",
                "scoreboard players remove #kgvl kgvl.abcd_0 2",
                "execute store result score #kgvl kgvl.abcd_2 run function abcd_main:1",
                "execute store result score #kgvl kgvl.abcd_1 run data get storage abcd:main Stack[-1].0",
                "data remove storage abcd:main Stack[-1]",
                "return run scoreboard players operation #kgvl kgvl.abcd_1 += #kgvl kgvl.abcd_2",
                ""),
            ["data/abcd_main/function/2.mcfunction"] =
                "$gamerule max_command_sequence_length $(SavedMaxSequenceLength)\n",
            ["data/abcd_main/function/3.mcfunction"] = "$say Fib's result is $(1).\n",
            ["data/abcd_admin/function/resume.mcfunction"] = string.Join("\n",
                "data remove storage abcd:main Stopped",
                "schedule function abcd_main:0 1t append",
                "say The datapack starts again.",
                "say Run \"function abcd_admin:resume\" to start it again.",
                $"tellraw @s [\"\",\"Build \",\"{DatapackSyntax.BUILD_ID_PLACEHOLDER}\"]",
                ""),
            ["data/abcd_main/function/4.mcfunction"] = string.Join("\n",
                $"execute if data storage abcd:main {{Stopped:\"{DatapackSyntax.BUILD_ID_PLACEHOLDER}\"}} run "
                    + "return 0",
                "data modify storage abcd:main 2 set value {1:0}",
                "execute store result storage abcd:main 2.1 int 1 run scoreboard players get #kgvl kgvl.abcd_1",
                "function abcd_main:3 with storage abcd:main 2",
                "function abcd_main:2 with storage abcd:main",
                "data remove storage abcd:main 2",
                "data remove storage abcd:main SavedMaxSequenceLength",
                "scoreboard objectives remove kgvl.abcd_0",
                "scoreboard objectives remove kgvl.abcd_1",
                "scoreboard objectives remove kgvl.abcd_2",
                "")
        };
        return (Model, Files);
    }

    /* Writes a model as the compiler does, into a new directory, which writing creates. */
    internal static bool WriteModel(DatapackModel model, string directory, CompilerMessageCollection messages)
    {
        return WriteModel(model, directory, DESCRIPTION, messages);
    }

    /* The files expected, the build's identifier put in for each placeholder: worked out here from the files
     * holding the placeholder, as the start of the SHA-256 of all of them, in the ordinal order of their paths, each
     * its path in UTF-8, a 0 byte, the length of its text in UTF-8 as 8 bytes, least significant first, and that
     * text. */
    internal static Dictionary<string, string> WithBuildId(Dictionary<string, string> files)
    {
        ArgumentNullException.ThrowIfNull(files, nameof(files));
        using MemoryStream Hashed = new();
        foreach ((string FilePath, string Text) in files.OrderBy(file => file.Key, StringComparer.Ordinal))
        {
            byte[] Content = new UTF8Encoding(false).GetBytes(Text);
            byte[] Length = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(Length, Content.Length);
            Hashed.Write(Encoding.UTF8.GetBytes(FilePath));
            Hashed.WriteByte(0);
            Hashed.Write(Length);
            Hashed.Write(Content);
        }
        string Identifier = Convert.ToHexStringLower(SHA256.HashData(Hashed.ToArray()))[..BUILD_ID_LENGTH];
        return files.ToDictionary(file => file.Key,
            file => file.Value.Replace(DatapackSyntax.BUILD_ID_PLACEHOLDER, Identifier));
    }


    // Private static methods.
    private static bool WriteModel(DatapackModel model,
        string directory,
        string description,
        CompilerMessageCollection messages)
    {
        return new DatapackWriter(new ErrorRepository(), messages).Write(model, directory, description,
            PROJECT_NAMESPACE, COMPILER_VERSION, Array.Empty<string>());
    }

    /* The files a model is written as, with a description, by their paths in the datapack, or null when it was not
     * written. */
    private static Dictionary<string, string>? ReadWritten(DatapackModel model, string description)
    {
        string OutputDirectory = CreateTemporaryPath();
        try
        {
            CompilerMessageCollection Messages = new();
            if (!WriteModel(model, OutputDirectory, description, Messages) || Messages.HasErrors)
            {
                return null;
            }
            return Directory.GetFiles(OutputDirectory, ALL_FILES_PATTERN, SearchOption.AllDirectories)
                .ToDictionary(path => Path.GetRelativePath(OutputDirectory, path)
                    .Replace(Path.DirectorySeparatorChar, PATH_SEPARATOR), path => File.ReadAllText(path));
        }
        finally
        {
            DeleteDirectory(OutputDirectory);
        }
    }

    /* Checks. */
    private static FailedTestResult? CheckText(string testName, string actual, string expected)
    {
        return (actual == expected) ? null
            : new(testName, string.Join(Environment.NewLine, "wrote", actual, "not", expected));
    }

    /* What the model has to refuse, by an exception of the kind given. */
    private static FailedTestResult? CheckRefused<TException>(string testName, Action action)
        where TException : Exception
    {
        try
        {
            action();
            return new(testName, $"was not refused with {typeof(TException).Name}");
        }
        catch (TException)
        {
            return null;
        }
    }

    /* A new path in the temporary directory, for a directory of the test's own, which writing makes. */
    private static string CreateTemporaryPath()
    {
        return Path.Combine(Path.GetTempPath(), TEMPORARY_DIRECTORY_PREFIX + Guid.NewGuid().ToString("N"));
    }

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    /* A model the writer has to refuse before it writes anything. */
    private static FailedTestResult? CheckWriterRefused(string testName, DatapackModel model)
    {
        string OutputDirectory = CreateTemporaryPath();
        try
        {
            FailedTestResult? Result = CheckRefused<InvalidOperationException>(testName,
                () => WriteModel(model, OutputDirectory, new CompilerMessageCollection()));
            if ((Result == null) && Directory.Exists(OutputDirectory))
            {
                return new(testName, "was refused after writing began");
            }
            return Result;
        }
        finally
        {
            DeleteDirectory(OutputDirectory);
        }
    }

    /* Groups. */
    private static IEnumerable<FailedTestResult?> CheckCommands()
    {
        foreach ((string TestName, DatapackCommand Command, string Expected) in GetCommandCases())
        {
            yield return CheckText(TestName, Command.Write(NAMES), Expected);
        }
    }

    /* The lines a text is cut into when it is longer than one message, as "say" commands. */
    private static IEnumerable<FailedTestResult?> CheckMessageLines()
    {
        string Pair = "\U0001F600";
        (string TestName, string Text, string[] Expected)[] Cases =
        {
            ("a text as long as the game reads, one message", new string('x', 256),
                new[] { new string('x', 256) }),
            ("a text cut at the space right after the most the game reads, which is dropped",
                new string('a', 250) + " bbbbb ccc", new[] { new string('a', 250) + " bbbbb", "ccc" }),
            ("a text cut at its last space within the most the game reads",
                new string('a', 200) + " " + new string('b', 100),
                new[] { new string('a', 200), new string('b', 100) }),
            ("a text with no space, cut after the most the game reads", new string('x', 300),
                new[] { new string('x', 256), new string('x', 44) }),
            ("a text whose only space starts it, cut after the most the game reads", " " + new string('x', 300),
                new[] { " " + new string('x', 255), new string('x', 45) }),
            ("a surrogate pair at the cut, kept whole in the next line",
                new string('x', 255) + Pair + new string('y', 10),
                new[] { new string('x', 255), Pair + new string('y', 10) }),
            ("a text of three lines", new string('a', 256) + " " + new string('b', 256) + " ccc",
                new[] { new string('a', 256), new string('b', 256), "ccc" })
        };
        foreach ((string TestName, string Text, string[] Expected) in Cases)
        {
            yield return CheckText(TestName, string.Join("\n", SayCommand.CreateLines(Text)
                .Select(line => line.Write(NAMES))), string.Join("\n", Expected.Select(line => "say " + line)));
        }
    }

    private static IEnumerable<FailedTestResult?> CheckRefusals()
    {
        Register Score = new("n");
        DatapackFunction Plain = new("plain");
        DatapackFunction Macro = new("macro", true);
        MacroLineCommand MacroLine = new(MacroLinePart.FromText("say "), MacroLinePart.FromArgument(KEY_A));

        /* What the game reads differently, or not at all. */
        yield return CheckRefused<ArgumentException>("a negative number added",
            () => new ScoreChangeCommand(ScoreChange.Add, Score, -1));
        yield return CheckRefused<ArgumentException>("a negative number removed",
            () => new ScoreChangeCommand(ScoreChange.Remove, Score, -1));
        yield return CheckRefused<ArgumentException>("an execute ending with a store",
            () => new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Score), null));
        yield return CheckRefused<ArgumentException>("an execute ending with a test of a function",
            () => new ExecuteCommand(new FunctionConditionClause(ExecuteTest.If, Plain), null));
        yield return CheckRefused<ArgumentException>("an execute with nothing",
            () => new ExecuteCommand(Array.Empty<ExecuteClause>(), null));
        yield return CheckRefused<ArgumentException>("a macro line run by an execute",
            () => new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.If, Score, ScoreRange.Exactly(1)),
                MacroLine));
        yield return CheckRefused<ArgumentException>("a macro line run by a return",
            () => new ReturnRunCommand(MacroLine));
        yield return CheckRefused<ArgumentException>("an empty range", () => ScoreRange.Between(9, 0));
        yield return CheckRefused<ArgumentException>("a range with no bound",
            () => new ScoreMatchesClause(ExecuteTest.If, Score, default));
        yield return CheckRefused<ArgumentException>("a macro function called without arguments",
            () => new FunctionCommand(Macro));
        yield return CheckRefused<ArgumentException>("a plain function called with arguments",
            () => new FunctionCommand(Plain, FRAME));
        yield return CheckRefused<ArgumentException>("a macro function tested",
            () => new FunctionConditionClause(ExecuteTest.If, Macro));
        yield return CheckRefused<ArgumentException>("a macro function scheduled",
            () => new ScheduleFunctionCommand(Macro, 1));
        yield return CheckRefused<ArgumentException>("a function scheduled for the tick it is in",
            () => new ScheduleFunctionCommand(Plain, 0));
        yield return CheckRefused<ArgumentException>("an empty message", () => new SayCommand(""));
        yield return CheckRefused<ArgumentException>("a message longer than the game reads",
            () => new SayCommand(new string('x', 257)));
        yield return CheckRefused<ArgumentException>("a message with a selector", () => new SayCommand("hi @a"));
        yield return CheckRefused<ArgumentException>("a message with a selector in a word",
            () => new SayCommand("mail@example.com"));
        yield return CheckRefused<ArgumentException>("a message with a line break", () => new SayCommand("a\nb"));
        yield return CheckRefused<ArgumentException>("a message ending in a space", () => new SayCommand("a "));
        yield return CheckRefused<ArgumentException>("a message ending in a control character",
            () => new SayCommand("a\t"));
        yield return CheckRefused<ArgumentException>("a message joining the next line",
            () => new SayCommand("a\\"));
        yield return CheckRefused<ArgumentException>("an empty text cut into messages",
            () => SayCommand.CreateLines(""));
        yield return CheckRefused<ArgumentException>("a selector which a cut into messages would part",
            () => SayCommand.CreateLines(new string('x', 255) + "@a and more"));
        yield return CheckRefused<ArgumentException>("a long text ending in a space",
            () => SayCommand.CreateLines(new string('x', 200) + " " + new string('x', 100) + " "));
        yield return CheckRefused<ArgumentException>("a long text whose cut leaves a line ending in a space",
            () => SayCommand.CreateLines(new string('x', 200) + "  " + new string('x', 100)));
        yield return CheckRefused<ArgumentException>("a long text with a line break",
            () => SayCommand.CreateLines(new string('x', 200) + "\n" + new string('x', 100)));
        yield return CheckRefused<ArgumentException>("a macro line with no argument",
            () => new MacroLineCommand(MacroLinePart.FromText("say hi")));
        yield return CheckRefused<ArgumentException>("a macro line starting an argument in its text",
            () => new MacroLineCommand(MacroLinePart.FromText("say $(b) "), MacroLinePart.FromArgument(KEY_A)));
        yield return CheckRefused<ArgumentException>("a macro line starting an argument across its texts",
            () => new MacroLineCommand(MacroLinePart.FromArgument(KEY_A), MacroLinePart.FromText(" $"),
                MacroLinePart.FromText("(b)")));
        yield return CheckRefused<ArgumentException>("a macro line starting with a space",
            () => new MacroLineCommand(MacroLinePart.FromText(" say "), MacroLinePart.FromArgument(KEY_A)));
        yield return CheckRefused<ArgumentException>("a macro line joining the next line",
            () => new MacroLineCommand(MacroLinePart.FromText("say "), MacroLinePart.FromArgument(KEY_A),
                MacroLinePart.FromText("\\")));
        yield return CheckRefused<ArgumentException>("a macro line with a line break",
            () => new MacroLineCommand(MacroLinePart.FromText("say\n"), MacroLinePart.FromArgument(KEY_A)));

        /* Names. */
        yield return CheckRefused<ArgumentException>("a key holding a path's separator",
            () => StorageKey.CreateFixed("a.b"));
        yield return CheckRefused<ArgumentException>("a key holding a space", () => StorageKey.CreateFixed("a b"));
        yield return CheckRefused<ArgumentException>("an empty key", () => StorageKey.CreateFixed(""));
        yield return CheckRefused<ArgumentException>("an admin function named in capitals",
            () => DatapackFunction.CreateAdmin("Resume", "resume"));
        yield return CheckRefused<ArgumentException>("an admin function in a directory",
            () => DatapackFunction.CreateAdmin("a/resume", "resume"));
        yield return CheckRefused<ArgumentException>("a list of two kinds of tag",
            () => new NbtList(new NbtInt(1), new NbtCompound()));
        yield return CheckRefused<ArgumentException>("a compound holding a key twice",
            () => new NbtCompound((StorageKey.CreateFixed("Value"), new NbtInt(1)),
                (StorageKey.CreateFixed("Value"), new NbtInt(2))));
        yield return CheckRefused<NotImplementedException>("a table, which the writer does not name",
            () => new DatapackWriter(new ErrorRepository(), new CompilerMessageCollection())
                .GetTableIdentifier(new IntTable("pair", Score, new[] { 1 })));

        /* Models the writer refuses. */
        DatapackModel MacroLineInPlain = new();
        DatapackFunction PlainWithMacroLine = new("plain");
        PlainWithMacroLine.Commands.Add(MacroLine);
        MacroLineInPlain.Functions.Add(PlainWithMacroLine);
        yield return CheckWriterRefused("a macro line in a plain function", MacroLineInPlain);

        DatapackModel TwoAdmins = new();
        TwoAdmins.Functions.Add(DatapackFunction.CreateAdmin("resume", "resume"));
        TwoAdmins.Functions.Add(DatapackFunction.CreateAdmin("resume", "resume again"));
        yield return CheckWriterRefused("two admin functions of one name", TwoAdmins);
    }

    /* The files the writer writes for the model, by their paths in the datapack, and their text. */
    private static IEnumerable<FailedTestResult?> CheckWriter()
    {
        (DatapackModel Model, Dictionary<string, string> WithPlaceholder) = CreateWriterCase();
        Dictionary<string, string> Expected = WithBuildId(WithPlaceholder);
        Dictionary<string, string>? Actual = ReadWritten(Model, DESCRIPTION);
        if (Actual == null)
        {
            yield return new("the writer's datapack", "was not written");
            yield break;
        }

        foreach (string FilePath in Expected.Keys.Union(Actual.Keys).Order(StringComparer.Ordinal))
        {
            if (!Actual.TryGetValue(FilePath, out string? ActualText))
            {
                yield return new($"the writer's {FilePath}", "was not written");
            }
            else if (!Expected.TryGetValue(FilePath, out string? ExpectedText))
            {
                yield return new($"the writer's {FilePath}", "was written, and should not be");
            }
            else
            {
                yield return CheckText($"the writer's {FilePath}", ActualText, ExpectedText);
            }
        }
    }

    /* The build's identifier: the same for the same files, and another when one file differs, as pack.mcmeta does
     * with another description. */
    private static IEnumerable<FailedTestResult?> CheckBuildId()
    {
        Dictionary<string, string>? First = ReadWritten(CreateWriterCase().Model, DESCRIPTION);
        Dictionary<string, string>? Again = ReadWritten(CreateWriterCase().Model, DESCRIPTION);
        Dictionary<string, string>? Changed = ReadWritten(CreateWriterCase().Model, DESCRIPTION + " changed");
        if ((First == null) || (Again == null) || (Changed == null))
        {
            yield return new("the build's identifier", "a datapack was not written");
            yield break;
        }
        string FirstId = BUILD_ID_PATTERN.Match(First[END_FILE]).Groups[1].Value;
        string ChangedId = BUILD_ID_PATTERN.Match(Changed[END_FILE]).Groups[1].Value;
        yield return CheckText("the build's identifier of the same files", BUILD_ID_PATTERN.Match(Again[END_FILE])
            .Groups[1].Value, FirstId);
        yield return ((ChangedId.Length == BUILD_ID_LENGTH) && (ChangedId != FirstId)) ? null
            : new("the build's identifier of another description", $"is {ChangedId}, as the first's {FirstId}");
    }

    /* What a call of each function of a model costs at most of the command quota, and what each kind of command
     * costs, every call of FIB counted as FIB_COST and of RESTORE as RESTORE_COST. */
    private static IEnumerable<FailedTestResult?> CheckCosts()
    {
        Register Score = new("n");
        Func<DatapackFunction, long?> CallCost = function => ReferenceEquals(function, FIB) ? FIB_COST
            : ReferenceEquals(function, RESTORE) ? RESTORE_COST : null;
        (string TestName, DatapackCommand Command, long? Expected)[] Commands =
        {
            ("a command", new ObjectiveAddCommand(Score), 1),
            ("a test and what it runs", new ExecuteCommand(
                new ScoreMatchesClause(ExecuteTest.If, Score, ScoreRange.AtMost(1)),
                new ReturnRunCommand(new ScoreGetCommand(Score))), 2),
            ("a test and a call", new ExecuteCommand(
                new ScoreMatchesClause(ExecuteTest.Unless, Score, ScoreRange.Exactly(0)), new FunctionCommand(FIB)),
                1 + FIB_COST),
            ("a call", new FunctionCommand(FIB), FIB_COST),
            ("a macro function's call", new FunctionCommand(RESTORE, null), RESTORE_COST),
            ("a return of a value", new ReturnValueCommand(1), 0),
            ("a return failing", new ReturnFailCommand(), 0),
            ("a tail call", new ReturnRunCommand(new FunctionCommand(FIB)), FIB_COST),
            ("a test of a function, then of a score", new ExecuteCommand(new ExecuteClause[]
            {
                new FunctionConditionClause(ExecuteTest.If, FIB),
                new ScoreMatchesClause(ExecuteTest.If, Score, ScoreRange.Exactly(1))
            }, null), FIB_COST + 1),
            ("a call's result stored", new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Score),
                new FunctionCommand(FIB)), 1 + FIB_COST),
            ("a match of the storage's root which returns", new ExecuteCommand(
                new DataConditionClause(ExecuteTest.If, STOPPED, new NbtBuildId()), new ReturnValueCommand(0)), 1),
            ("a test of the storage, a store and a query", new ExecuteCommand(new ExecuteClause[]
            {
                new DataConditionClause(ExecuteTest.Unless, new StoragePlace(SAVED_LENGTH)),
                new StoreStorageClause(StoreKind.Result, new StoragePlace(SAVED_LENGTH), 1)
            }, new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null)), 3),
            ("an execute run by an execute", new ExecuteCommand(
                new ScoreMatchesClause(ExecuteTest.If, Score, ScoreRange.Exactly(0)),
                new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.Unless, Score, ScoreRange.Exactly(0)),
                    new ReturnFailCommand())), 2),
            ("a message naming a function, which it does not call",
                new SayCommand("Run \"function test_admin:resume\""), 1),
            ("a function scheduled, which runs later", new ScheduleFunctionCommand(FIB, 1), 1),
            ("the command limit set when it is saved", new ExecuteCommand(
                new DataConditionClause(ExecuteTest.If, new StoragePlace(SAVED_LENGTH)),
                new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, 24)), 2),
            ("a macro line, whose command is only known when it runs", new MacroLineCommand(
                MacroLinePart.FromText("say "), MacroLinePart.FromArgument(KEY_A)), null),
            ("a macro line of a known cost, which becomes one command", new MacroLineCommand(1,
                MacroLinePart.FromText("gamerule max_command_sequence_length "),
                MacroLinePart.FromArgument(SAVED_LENGTH)), 1)
        };
        foreach ((string TestName, DatapackCommand Command, long? Expected) in Commands)
        {
            long? Actual = Command.GetMostCost(CallCost);
            yield return (Actual == Expected) ? null
                : new($"the cost of {TestName}", $"is {Actual?.ToString() ?? "unknown"}, not "
                    + $"{Expected?.ToString() ?? "unknown"}");
        }

        /* Leaf costs its call and two commands; Twice its call, a call of Leaf and a test of Leaf and of a score;
         * Top its call, a store and a call of Twice, a call of Leaf and a tail call of Twice. A function calling
         * itself, one holding a macro line whose cost is not known, and those calling them have no bound, while a
         * function calling one whose macro line's cost is given costs its call, that call, the line and a command;
         * and a chain of calls each making two of the next counts as MAX_COUNTED once over it. */
        DatapackFunction Leaf = new("leaf");
        Leaf.Commands.AddRange(new DatapackCommand[]
        {
            new ObjectiveAddCommand(Score), new ScoreChangeCommand(ScoreChange.Set, Score, 1),
            new ReturnValueCommand(0)
        });
        DatapackFunction Twice = new("twice");
        Twice.Commands.AddRange(new DatapackCommand[]
        {
            new FunctionCommand(Leaf),
            new ExecuteCommand(new ExecuteClause[]
            {
                new FunctionConditionClause(ExecuteTest.If, Leaf),
                new ScoreMatchesClause(ExecuteTest.If, Score, ScoreRange.Exactly(1))
            }, null)
        });
        DatapackFunction Top = new("top");
        Top.Commands.AddRange(new DatapackCommand[]
        {
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Score), new FunctionCommand(Twice)),
            new FunctionCommand(Leaf),
            new ReturnRunCommand(new FunctionCommand(Twice))
        });
        DatapackFunction Loop = new("loop");
        Loop.Commands.AddRange(new DatapackCommand[]
        {
            new ScoreChangeCommand(ScoreChange.Add, Score, 1), new FunctionCommand(Loop)
        });
        DatapackFunction CallsLoop = new("calls loop");
        CallsLoop.Commands.Add(new FunctionCommand(Loop));
        DatapackFunction Macro = new("macro", true);
        Macro.Commands.Add(new MacroLineCommand(MacroLinePart.FromText("say "), MacroLinePart.FromArgument(KEY_A)));
        DatapackFunction CallsMacro = new("calls macro");
        CallsMacro.Commands.Add(new FunctionCommand(Macro, null));
        DatapackFunction KnownMacro = new("known macro", true);
        KnownMacro.Commands.Add(new MacroLineCommand(1,
            MacroLinePart.FromText("gamerule max_command_sequence_length "),
            MacroLinePart.FromArgument(SAVED_LENGTH)));
        DatapackFunction CallsKnownMacro = new("calls known macro");
        CallsKnownMacro.Commands.AddRange(new DatapackCommand[]
        {
            new FunctionCommand(KnownMacro, null), new DataRemoveCommand(new StoragePlace(SAVED_LENGTH))
        });
        DatapackFunction Chain = new("chain 40");
        for (int Index = 39; Index >= 0; Index--)
        {
            DatapackFunction Next = Chain;
            Chain = new($"chain {Index}");
            Chain.Commands.AddRange(new[] { new FunctionCommand(Next), new FunctionCommand(Next) });
        }

        CommandQuotaBound Bound = new();
        (string TestName, DatapackFunction Function, long? Expected)[] Functions =
        {
            ("a function of commands", Leaf, 3),
            ("a function calling and testing another", Twice, 8),
            ("a function storing a call's result and calling", Top, 21),
            ("a function calling itself", Loop, null),
            ("a function calling one which calls itself", CallsLoop, null),
            ("a function calling a macro function", CallsMacro, null),
            ("a function calling a macro function whose line's cost is known", CallsKnownMacro, 4),
            ("a chain of calls doubling at each step", Chain, CommandQuotaBound.MAX_COUNTED)
        };
        foreach ((string TestName, DatapackFunction Function, long? Expected) in Functions)
        {
            long? Actual = Bound.GetMostCost(Function);
            yield return (Actual == Expected) ? null
                : new($"the bound of {TestName}", $"is {Actual?.ToString() ?? "none"}, not "
                    + $"{Expected?.ToString() ?? "none"}");
        }
    }

    /* What DatapackUses lists of a message's parts: the register of each score part, and the root of each storage
     * part's place, as the commands holding them are written. */
    private static IEnumerable<FailedTestResult?> CheckMessageUses()
    {
        Register Shown = new("shown");
        StorageKey Text = StorageKey.CreateGenerated("text");
        DatapackModel Model = new();
        DatapackFunction Sender = new("sender");
        Sender.Commands.Add(new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS, TextComponentValue.Join(
            TextComponentValue.ScoreOf(Shown), TextComponentValue.StoredAt(new StoragePlace(Text)))));
        Model.Functions.Add(Sender);
        DatapackUses Uses = new(Model);
        yield return CheckText("the registers a message reads", string.Join(", ", Uses.Registers), "shown");
        yield return CheckText("the storage roots a message reads", string.Join(", ", Uses.StorageRoots), "text");
    }

    /* What DatapackUses lists of the writer's model: each register and root once, in the order first named, the
     * roots of fixed keys by their names, and a macro function's arguments, read from the storage itself, no
     * root. */
    private static IEnumerable<FailedTestResult?> CheckUses()
    {
        (DatapackModel Model, _) = CreateWriterCase();
        DatapackUses Uses = new(Model);
        yield return CheckText("the registers used", string.Join(", ", Uses.Registers), "Fib.n, Fib.r, Fib.t");
        yield return CheckText("the storage roots used", string.Join(", ", Uses.StorageRoots),
            "SavedMaxSequenceLength, Stack, Stopped, the report's arguments");
    }


    // Inherited methods.
    public TestResults Test()
    {
        FailedTestResult?[] Results = CheckCommands()
            .Concat(CheckMessageLines())
            .Concat(CheckRefusals())
            .Concat(CheckCosts())
            .Concat(CheckWriter())
            .Concat(CheckBuildId())
            .Concat(CheckUses())
            .Concat(CheckMessageUses())
            .ToArray();
        return new(Results.Length, Results.OfType<FailedTestResult>().ToArray());
    }
}
