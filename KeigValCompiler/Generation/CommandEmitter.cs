using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* Writes a function lowered into the intermediate form as the commands of a datapack function, a statement at a
 * time: a constant set, added or removed by "scoreboard players set|add|remove", a copy and an operation by
 * "scoreboard players operation", and a message sent by "tellraw @a", or "title @a actionbar" above the hotbar, as
 * spec/audiences.md gives them for the audience of every player online.
 *
 * A condition is written as clauses of "execute", any-of of all-ofs of single tests, a negation taken down to its
 * single tests, "unless" for a negated one. Putting a single test into a register is one command,
 * "execute store success score <register> if|unless ...", which stores 1 when the test passes and 0 when it fails.
 * Any other condition sets the register to 0, and then to 1 under each of its all-ofs, one "execute" each, as an
 * "execute" which stops at a test before its last stores nothing. */
internal static class CommandEmitter
{
    // Internal static methods.
    internal static void Emit(LoweredFunction function, DatapackFunction target)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        ArgumentNullException.ThrowIfNull(target, nameof(target));

        foreach (LoweredStatement Statement in function.Body.Statements)
        {
            EmitStatement(Statement, target.Commands);
        }
    }


    // Private static methods.
    private static void EmitStatement(LoweredStatement statement, List<DatapackCommand> commands)
    {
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
                commands.Add(Send.IsActionBar
                    ? new TitleActionBarCommand(CommandSyntax.SELECTOR_ALL_PLAYERS, Send.Message)
                    : new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS, Send.Message));
                break;

            default:
                throw new InvalidOperationException($"{statement.GetType().Name} is no statement of the "
                    + "intermediate form which is written as commands.");
        }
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
    private static List<List<ExecuteClause>> GetAllOfs(LoweredCondition condition, bool isNegated)
    {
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
