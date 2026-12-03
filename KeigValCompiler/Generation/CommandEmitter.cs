using KeigValCompiler.Datapack;
using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* Writes the statements of the intermediate form which run no code under a condition as commands, for the
 * FunctionWriter, which writes the rest: a constant set, added or removed by "scoreboard players set|add|remove", a
 * copy and an operation by "scoreboard players operation", and a message sent by "tellraw @a", or "title @a
 * actionbar" above the hotbar, as spec/audiences.md gives them for the audience of every player online. A message
 * showing bools as their text first puts each into its place of the main storage, "data modify storage <main>
 * <place> set value "False"", then "execute if score <bool> matches 1 run data modify storage <main> <place> set
 * value "True"", and its storage parts read them there.
 *
 * A condition is written as clauses of "execute", any-of of all-ofs of single tests, a negation taken down to its
 * single tests, "unless" for a negated one. Putting a single test into a register is one command,
 * "execute store success score <register> if|unless ...", which stores 1 when the test passes and 0 when it fails.
 * Any other condition sets the register to 0, and then to 1 under each of its all-ofs, one "execute" each, as an
 * "execute" which stops at a test before its last stores nothing.
 *
 * A call is its arguments block, then "function <f>", or "execute store result score <register> run function <f>"
 * for a value which goes into a register, as spec/control_flow.md gives it. A return giving the KGVL function's
 * value as the datapack function's own is "return <value>" for a constant, and for a register "return run
 * scoreboard players get <register>", unless the command before it has the register's new value as its result, as
 * the operations of "scoreboard players" have, and the call of a function returning a value has its value: that
 * command is then run by "return run" in its place, so that the function's value is the command's result and a
 * call there is a tail call. The frame statements are written as "data modify storage <main> Stack append value
 * {}", "execute store result storage <main> Stack[-1].<key> int 1 run scoreboard players get <register>", "execute
 * store result score <register> run data get storage <main> Stack[-1].<key>", and "data remove storage <main>
 * Stack[-1]". */
internal static class CommandEmitter
{
    // Static fields.
    /* The stack, a list of frames, and the current frame, its last. */
    private static readonly StoragePlace STACK = new(StorageKey.CreateFixed(DatapackSyntax.STACK_KEY));
    private static readonly StoragePlace FRAME = STACK.Element(-1);


    // Internal static methods.
    /* Writes a statement which holds no block of control flow, a call's arguments block included. */
    internal static void EmitStatement(LoweredStatement statement,
        List<DatapackCommand> commands,
        IReadOnlyDictionary<LoweredFunction, DatapackFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(statement, nameof(statement));
        ArgumentNullException.ThrowIfNull(commands, nameof(commands));
        ArgumentNullException.ThrowIfNull(functions, nameof(functions));
        switch (statement)
        {
            case LoweredSet Set:
                commands.Add(new ScoreChangeCommand(ScoreChange.Set, Set.Target, Set.Value));
                break;

            case LoweredCopy Copy:
                commands.Add(new ScoreOperationCommand(Copy.Target, ScoreOperator.Assign, Copy.Source));
                break;

            case LoweredAdd Add:
                commands.Add((Add.Amount >= 0) ? new ScoreChangeCommand(ScoreChange.Add, Add.Target, Add.Amount)
                    : new ScoreChangeCommand(ScoreChange.Remove, Add.Target, -Add.Amount));
                break;

            case LoweredOperation Operation:
                commands.Add(new ScoreOperationCommand(Operation.Target, GetOperator(Operation.Operator),
                    Operation.Source));
                break;

            case LoweredSetCondition SetCondition:
                EmitSetCondition(SetCondition, commands);
                break;

            case LoweredSendMessage Send:
                foreach ((StoragePlace Place, Register Value) in Send.BoolTexts)
                {
                    commands.Add(new DataModifyValueCommand(Place, DataModification.Set,
                        new NbtString(KGVL.BOOLEAN_FALSE_TEXT)));
                    commands.Add(new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.If, Value,
                        ScoreRange.Exactly(1)), new DataModifyValueCommand(Place, DataModification.Set,
                        new NbtString(KGVL.BOOLEAN_TRUE_TEXT))));
                }
                commands.Add(Send.IsActionBar
                    ? new TitleActionBarCommand(CommandSyntax.SELECTOR_ALL_PLAYERS, Send.Message)
                    : new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS, Send.Message));
                break;

            case LoweredCall Call:
                EmitArguments(Call, commands, functions);
                DatapackCommand Run = new FunctionCommand(GetFunction(Call.Callee, functions));
                commands.Add((Call.Result == null) ? Run
                    : new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Call.Result), Run));
                break;

            case LoweredPushFrame:
                commands.Add(new DataModifyValueCommand(STACK, DataModification.Append, new NbtCompound()));
                break;

            case LoweredSave Save:
                commands.Add(new ExecuteCommand(new StoreStorageClause(StoreKind.Result, FRAME.Key(Save.Key), 1),
                    new ScoreGetCommand(Save.Register)));
                break;

            case LoweredRestore Restore:
                commands.Add(new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Restore.Register),
                    new DataGetCommand(FRAME.Key(Restore.Key), null)));
                break;

            case LoweredPopFrame:
                commands.Add(new DataRemoveCommand(FRAME));
                break;

            default:
                throw new InvalidOperationException($"{statement.GetType().Name} is no statement of the "
                    + "intermediate form which is written as commands.");
        }
    }

    /* Writes a call's arguments block, the statements giving the called function's parameters their values. */
    internal static void EmitArguments(LoweredCall call,
        List<DatapackCommand> commands,
        IReadOnlyDictionary<LoweredFunction, DatapackFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(call, nameof(call));
        foreach (LoweredStatement Argument in call.Arguments.Statements)
        {
            EmitStatement(Argument, commands, functions);
        }
    }

    /* Writes a return giving the KGVL function's value as the datapack function's own: of a constant, of the
     * register the command before it gives its result to, run by "return run" in its place, or of a register as
     * "scoreboard players get" gives it. The statement before it is the one whose command the commands end with, or
     * null when they end with none. */
    internal static void EmitValueReturn(LoweredReturn statement,
        LoweredStatement? previous,
        List<DatapackCommand> commands,
        IReadOnlyDictionary<LoweredFunction, DatapackFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(statement, nameof(statement));
        ArgumentNullException.ThrowIfNull(commands, nameof(commands));
        ArgumentNullException.ThrowIfNull(functions, nameof(functions));
        if (!statement.HasValue)
        {
            throw new ArgumentException("A return giving no value gives the function's caller nothing to read.",
                nameof(statement));
        }
        if (statement.IsConstant)
        {
            commands.Add(new ReturnValueCommand(statement.Constant));
            return;
        }

        Register Value = statement.Value!;
        switch (previous)
        {
            case LoweredOperation Operation when ReferenceEquals(Operation.Target, Value):
            case LoweredCopy Copy when ReferenceEquals(Copy.Target, Value):
            case LoweredAdd Add when ReferenceEquals(Add.Target, Value):
                commands[^1] = new ReturnRunCommand(commands[^1]);
                return;

            case LoweredCall Call when ReferenceEquals(Call.Result, Value):
                commands[^1] = new ReturnRunCommand(new FunctionCommand(GetFunction(Call.Callee, functions)));
                return;

            default:
                commands.Add(new ReturnRunCommand(new ScoreGetCommand(Value)));
                return;
        }
    }

    /* The datapack function made for a KGVL function. */
    internal static DatapackFunction GetFunction(LoweredFunction function,
        IReadOnlyDictionary<LoweredFunction, DatapackFunction> functions)
    {
        if (!functions.TryGetValue(function, out DatapackFunction? Found))
        {
            throw new InvalidOperationException($"\"{function.Function}\" is called, but no function of the "
                + "datapack is made for it.");
        }
        return Found;
    }

    private static void EmitSetCondition(LoweredSetCondition setCondition, List<DatapackCommand> commands)
    {
        List<List<ExecuteClause>> AllOfs = GetAllOfs(setCondition.Condition, false);
        if ((AllOfs.Count == 1) && (AllOfs[0].Count == 1))
        {
            commands.Add(new ExecuteCommand(new ExecuteClause[]
            {
                new StoreScoreClause(StoreKind.Success, setCondition.Target),
                AllOfs[0][0]
            }, null));
            return;
        }

        commands.Add(new ScoreChangeCommand(ScoreChange.Set, setCondition.Target, 0));
        foreach (List<ExecuteClause> AllOf in AllOfs)
        {
            commands.Add(new ExecuteCommand(AllOf, new ScoreChangeCommand(ScoreChange.Set, setCondition.Target, 1)));
        }
    }

    /* A condition as any-of of all-ofs, each all-of the clauses of one "execute", the condition negated when it
     * stands under an odd number of negations. */
    internal static List<List<ExecuteClause>> GetAllOfs(LoweredCondition condition, bool isNegated)
    {
        ArgumentNullException.ThrowIfNull(condition, nameof(condition));
        ExecuteTest Test = isNegated ? ExecuteTest.Unless : ExecuteTest.If;
        switch (condition)
        {
            case LoweredComparison Comparison:
                return new() { new() { new ScoreComparisonClause(Test, Comparison.Left,
                    GetComparison(Comparison.Operator), Comparison.Right) } };

            case LoweredRangeTest Range:
                return new() { new() { new ScoreMatchesClause(Test, Range.Register, GetRange(Range)) } };

            case LoweredNot Not:
                return GetAllOfs(Not.Condition, !isNegated);

            case LoweredAllOf AllOf:
                return isNegated ? Join(AllOf.Conditions, true) : Distribute(AllOf.Conditions, false);

            case LoweredAnyOf AnyOf:
                return isNegated ? Distribute(AnyOf.Conditions, true) : Join(AnyOf.Conditions, false);

            default:
                throw new InvalidOperationException($"{condition.GetType().Name} is no condition of the "
                    + "intermediate form which is written as clauses.");
        }
    }

    /* Any-of of conditions: the all-ofs of each, one after another. */
    private static List<List<ExecuteClause>> Join(IEnumerable<LoweredCondition> conditions, bool isNegated)
    {
        return conditions.SelectMany(condition => GetAllOfs(condition, isNegated)).ToList();
    }

    /* All-of of conditions: an all-of for each way of taking one all-of of each condition. */
    private static List<List<ExecuteClause>> Distribute(IEnumerable<LoweredCondition> conditions, bool isNegated)
    {
        List<List<ExecuteClause>> AllOfs = new() { new() };
        foreach (LoweredCondition Condition in conditions)
        {
            List<List<ExecuteClause>> Next = new();
            foreach (List<ExecuteClause> AllOf in AllOfs)
            {
                foreach (List<ExecuteClause> Other in GetAllOfs(Condition, isNegated))
                {
                    Next.Add(AllOf.Concat(Other).ToList());
                }
            }
            AllOfs = Next;
        }
        return AllOfs;
    }

    /* A range of the form "execute if score ... matches" reads: one value alone, or a side left open where the
     * range reaches int.MinValue or int.MaxValue. */
    private static ScoreRange GetRange(LoweredRangeTest range)
    {
        if (range.Min == range.Max)
        {
            return ScoreRange.Exactly(range.Min);
        }
        if (range.Min == int.MinValue)
        {
            return ScoreRange.AtMost(range.Max);
        }
        return (range.Max == int.MaxValue) ? ScoreRange.AtLeast(range.Min)
            : ScoreRange.Between(range.Min, range.Max);
    }

    private static ScoreOperator GetOperator(LoweredOperator loweredOperator)
    {
        return loweredOperator switch
        {
            LoweredOperator.Add => ScoreOperator.Add,
            LoweredOperator.Subtract => ScoreOperator.Subtract,
            LoweredOperator.Multiply => ScoreOperator.Multiply,
            _ => throw new InvalidOperationException($"{loweredOperator} is no operator of the intermediate form.")
        };
    }

    private static ScoreComparison GetComparison(LoweredComparisonOperator comparisonOperator)
    {
        return comparisonOperator switch
        {
            LoweredComparisonOperator.Less => ScoreComparison.Less,
            LoweredComparisonOperator.LessOrEqual => ScoreComparison.LessOrEqual,
            LoweredComparisonOperator.Equal => ScoreComparison.Equal,
            LoweredComparisonOperator.GreaterOrEqual => ScoreComparison.GreaterOrEqual,
            LoweredComparisonOperator.Greater => ScoreComparison.Greater,
            _ => throw new InvalidOperationException($"{comparisonOperator} is no comparison of the intermediate "
                + "form.")
        };
    }
}
