using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* Writes a function lowered into the intermediate form, its frames in it, as datapack functions, in the forms
 * spec/control_flow.md gives: its own, which its callers call, and one for each branch, conditional statement and
 * loop which needs one, every one of them working on the function's registers. The statements which run no code
 * under a condition are the CommandEmitter's.
 *
 * An "if" with one branch is "execute if <condition> run <branch>": the branch's one command, when it is written as
 * one, or a call of a function of its own. A branch which never reaches its end, leaving by "return", "break" or
 * "continue" on every path, is written as part of the code around it, its function called with "return run", so
 * that what it returns is what that code returns. A branch which leaves on some paths only is written in a function
 * which returns 1 where it leaves and ends without a "return" where it reaches its end, called with "execute if
 * <condition> if function <branch> run ...", which leaves in turn: the KGVL function's own datapack function
 * returns "return run scoreboard players get <returned value>", where the branch put the value it returned, a
 * loop's round returns as below, and a branch's function returns 1 as well.
 *
 * An "if" with an "else" which is the last code of its function, or after which nothing runs, is "execute if
 * <condition> run return run <then branch>" and the else branch after it, so that the else branch runs only when
 * the then branch does not; otherwise the whole statement is put into a function of its own in that form, called as
 * a branch is. An "else if" is an else branch holding the next "if", which is so the last code of the statement's
 * function. An "if" and "else" whose branches are one command each, both only giving the same register a value, as
 * a "?:" into a register does, is instead the else branch's command, then the then branch's under the condition,
 * which needs no function, where the condition and the then branch read nothing the else branch's command changes;
 * it is written so where it would otherwise need a function, as one of its own or for its then branch, and not where
 * a call tested in its condition would run after the else branch's command. A condition which is any-of of several
 * all-ofs is one line for each of them in that form, the first one passing running the branch and returning; an
 * "if" with one branch which can reach its end with such a condition is put into a function of its own for it. A
 * condition testing whether a bool function called right before it returned true is "if function" itself, when
 * nothing reads the call's value later. A branch which reaches its end is never run by "return run" where the
 * datapack function's value is read, as its command's own value would be taken for one: it is a function of its own
 * there, written as a branch's function called with "if function" is, so that an "if" and "else" ending it gives no
 * value either.
 *
 * A loop is a function its rounds run as, each calling it again for the next round at the end of the body: "while"
 * and "for" test their condition first, with "execute unless <condition> run return 0", and "do" after the body;
 * "break" is "return 0" in the round, and "continue" goes on as the end of the body does, through a function of its
 * own when that is more than one command. A loop whose body cannot return from the KGVL function calls the next
 * round with "function", and is started with "function"; one which can calls it with "return run function", so that
 * a round's value is the loop's, 1 when it returned, the value in the returned value register, and 0 when it ended,
 * and is started with "execute if function <loop> run ...", which leaves as for a branch.
 *
 * A "break" or a "continue" in a branch's function which reaches its end on some paths makes it return 1 as well,
 * which ends its round: a "continue" first starts the next round from the branch's function, as the end of the body
 * would, through a function running the iterators, the test and the call, which then returns 1. In a loop whose
 * body can also return, the round has to tell whether a branch's function which returned 1 returned from the KGVL
 * function or ended the loop: every such branch's function in its body then puts 1 for the one and 0 for the other
 * into the outcome register before returning 1, a "continue" storing what the rounds it started returned, and the
 * round returns "return run scoreboard players get <outcome>". */
internal sealed class FunctionWriter
{
    // Static fields.
    private const string BRANCH_ORIGIN = "a branch";
    private const string CHOICE_ORIGIN = "a conditional statement";
    private const string LOOP_ORIGIN = "a loop";
    private const string STEP_ORIGIN = "a loop's next round";
    private const string RETURNED_ORIGIN = "a return from a loop";
    private const string ORIGIN_SEPARATOR = ", ";
    private const int LEFT = 1;
    private const int ENDED = 0;


    // Private fields.
    private readonly LoweredFunction _function;
    private readonly IReadOnlyDictionary<LoweredFunction, DatapackFunction> _functions;
    private readonly Liveness _liveness;
    private readonly string _name;

    /* The functions made for the function's code, in the order they were made, some of which a later choice may
     * leave unused. */
    private readonly List<DatapackFunction> _made = new();

    /* The function returning 1 after putting 1 into the outcome register, made when first needed. */
    private DatapackFunction? _returnedFromLoop = null;

    /* The commands each block was written as, by the block, how its context writes it, and whether it was written
     * as a function's tail, so that a block written again the same way, as when it is first tried as one command,
     * is written once, and nesting costs no more than the code nested. */
    private readonly Dictionary<(IReadOnlyList<LoweredStatement> Block, bool IsValueReturned, bool IsSignalling,
        bool IsLoopRound, LoopWriting? Loop, bool IsTail), List<DatapackCommand>> _written = new();

    /* Each loop's writing, once its rounds are written, by the loop: a loop's rounds do not depend on the code
     * around it, so a loop is written once however often that code is, and the blocks written inside its rounds
     * keep their memo. */
    private readonly Dictionary<LoweredLoop, LoopWriting> _loops = new(ReferenceEqualityComparer.Instance);


    // Constructors.
    /* A writer of a function, whose frames are in its body, a call naming the function made for the function it
     * calls. */
    internal FunctionWriter(LoweredFunction function,
        IReadOnlyDictionary<LoweredFunction, DatapackFunction> functions,
        string name)
    {
        _function = function ?? throw new ArgumentNullException(nameof(function));
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));
        _name = name ?? throw new ArgumentNullException(nameof(name));
        _liveness = new(function);
    }


    // Internal methods.
    /* Writes the function into the datapack function made for it, and gives the functions made for its branches,
     * conditional statements and loops, each called by another, in the order they are first called in. */
    internal IReadOnlyList<DatapackFunction> Write()
    {
        DatapackFunction Entry = CommandEmitter.GetFunction(_function, _functions);
        WriteBlock(_function.Body.Statements, Entry.Commands, WritingContext.ForEntry(), true);
        return GetCalled(Entry);
    }


    // Private static methods.
    /* A command run under the clauses of an all-of, the clauses of an "execute" it is joining theirs. */
    private static DatapackCommand Guard(IEnumerable<ExecuteClause> clauses, DatapackCommand command)
    {
        return (command is ExecuteCommand Inner) ? new ExecuteCommand(clauses.Concat(Inner.Clauses), Inner.Command)
            : new ExecuteCommand(clauses, command);
    }

    /* Whether nothing is written after a block's statement in its function. */
    private static bool IsTail(IReadOnlyList<LoweredStatement> block, int index, bool isBlockTail)
    {
        return isBlockTail && ((index == block.Count - 1) || !PathAnalysis.CanReachEnd(block[index]));
    }

    /* Whether a command ends its function, as a branch which never reaches its end has to when it is written as one
     * command. */
    private static bool IsReturning(DatapackCommand command)
    {
        return command is ReturnRunCommand or ReturnValueCommand or ReturnFailCommand;
    }

    /* Whether a statement is one command which does nothing but give one register a value. */
    private static bool IsOnlyGivingValue(LoweredStatement statement)
    {
        return (statement is LoweredSet or LoweredCopy or LoweredAdd or LoweredOperation)
            || ((statement is LoweredSetCondition SetCondition) && SetCondition.Condition.IsSingleTest);
    }

    /* Checks that a "break" or a "continue" in a branch's function is written as its loop is: one whose body can
     * return needs the outcome register for it, and is written again using it when it does not yet. */
    private static void CheckSignalling(WritingContext context, LoopWriting loop)
    {
        if (!context.IsSignalling)
        {
            throw new InvalidOperationException("A \"break\" or a \"continue\" is written outside its loop's round "
                + "and outside a branch's function.");
        }
        if (loop.CanReturn && !loop.UsesOutcome)
        {
            loop.NeedsOutcome = true;
        }
    }

    /* Adds the functions made which a function calls or tests, in the order its commands do, each followed by those
     * it calls first. */
    private static void AddCalled(DatapackFunction function,
        HashSet<DatapackFunction> made,
        List<DatapackFunction> called,
        HashSet<DatapackFunction> seen)
    {
        foreach (DatapackFunction Referred in function.Commands.SelectMany(GetReferred))
        {
            if (made.Contains(Referred) && seen.Add(Referred))
            {
                called.Add(Referred);
                AddCalled(Referred, made, called, seen);
            }
        }
    }

    /* The functions a function's commands call or test. */
    private static IEnumerable<DatapackFunction> GetReferred(DatapackCommand command)
    {
        return command switch
        {
            FunctionCommand Call => new[] { Call.Function },
            ReturnRunCommand Return => GetReferred(Return.Command),
            ExecuteCommand Execute => Execute.Clauses.OfType<FunctionConditionClause>()
                .Select(clause => clause.Function)
                .Concat((Execute.Command == null) ? Enumerable.Empty<DatapackFunction>()
                    : GetReferred(Execute.Command)),
            _ => Enumerable.Empty<DatapackFunction>()
        };
    }


    // Private methods.
    /* The functions made which the function's own calls or tests, directly or not, in the order they are first
     * called in, each followed by those it calls first: a function made for a choice tried and dropped is called by
     * none. */
    private List<DatapackFunction> GetCalled(DatapackFunction entry)
    {
        HashSet<DatapackFunction> Made = new(_made, ReferenceEqualityComparer.Instance);
        List<DatapackFunction> Called = new();
        HashSet<DatapackFunction> Seen = new(ReferenceEqualityComparer.Instance);
        AddCalled(entry, Made, Called, Seen);
        return Called;
    }

    /* A new function for the function's code. */
    private DatapackFunction Make(string origin)
    {
        DatapackFunction Made = new(_name + ORIGIN_SEPARATOR + origin);
        _made.Add(Made);
        return Made;
    }

    /* A new function holding a block's code, which nothing follows there. */
    private DatapackFunction MakeWith(IReadOnlyList<LoweredStatement> block, WritingContext context, string origin)
    {
        DatapackFunction Made = Make(origin);
        WriteBlock(block, Made.Commands, context, true);
        return Made;
    }

    /* A block's code as one command, or null when it takes more than one. */
    private DatapackCommand? TryWriteOne(IReadOnlyList<LoweredStatement> block, WritingContext context, bool isTail)
    {
        List<DatapackCommand> Commands = new();
        WriteBlock(block, Commands, context, isTail);
        return (Commands.Count == 1) ? Commands[0] : null;
    }

    /* Statements in order, into a function's commands; nothing follows them there when they are its tail. A
     * statement after one which never reaches its end is never written. A block is written once in each way it is
     * written, the commands it was written as kept for the next time. */
    private void WriteBlock(IReadOnlyList<LoweredStatement> block,
        List<DatapackCommand> commands,
        WritingContext context,
        bool isTail)
    {
        (IReadOnlyList<LoweredStatement>, bool, bool, bool, LoopWriting?, bool) Key = (block,
            context.IsValueReturned, context.IsSignalling, context.IsLoopRound, context.Loop, isTail);
        if (!_written.TryGetValue(Key, out List<DatapackCommand>? Written))
        {
            Written = new();
            WriteStatements(block, Written, context, isTail);
            _written.Add(Key, Written);
        }
        commands.AddRange(Written);
    }

    /* Statements in order, into the empty list of commands a block is first written as. */
    private void WriteStatements(IReadOnlyList<LoweredStatement> block,
        List<DatapackCommand> commands,
        WritingContext context,
        bool isTail)
    {
        LoweredStatement? Previous = null;
        for (int Index = 0; Index < block.Count; Index++)
        {
            LoweredStatement Statement = block[Index];
            if ((Statement is LoweredCall Call) && (Index + 1 < block.Count) && (block[Index + 1] is LoweredIf If)
                && IsTestOfCall(Call, If.Condition, _liveness.GetLiveAfterTest(If), out bool IsNegatedCall))
            {
                CommandEmitter.EmitArguments(Call, commands, _functions);
                Index++;
                Statement = If;
                WriteIf(If, commands, context, IsTail(block, Index, isTail),
                    new FunctionConditionClause(IsNegatedCall ? ExecuteTest.Unless : ExecuteTest.If,
                    CommandEmitter.GetFunction(Call.Callee, _functions)));
            }
            else
            {
                WriteStatement(Statement, Previous, commands, context, IsTail(block, Index, isTail));
            }

            if (!PathAnalysis.CanReachEnd(Statement))
            {
                return;
            }
            Previous = Statement;
        }
    }

    private void WriteStatement(LoweredStatement statement,
        LoweredStatement? previous,
        List<DatapackCommand> commands,
        WritingContext context,
        bool isTail)
    {
        switch (statement)
        {
            case LoweredReturn Return:
                WriteReturn(Return, previous, commands, context);
                return;

            case LoweredBreak:
                commands.AddRange(GetBreak(context));
                return;

            case LoweredContinue:
                commands.AddRange(GetContinue(context));
                return;

            case LoweredIf If:
                WriteIf(If, commands, context, isTail, null);
                return;

            case LoweredLoop Loop:
                WriteLoop(Loop, commands, context);
                return;

            default:
                CommandEmitter.EmitStatement(statement, commands, _functions);
                return;
        }
    }

    /* Whether a condition tests whether a call to a bool function right before it returned true, or false when it
     * is negated, the call's value going into a temporary which nothing reads after the test, so that "if|unless
     * function" can call it there in its place. */
    private bool IsTestOfCall(LoweredCall call,
        LoweredCondition condition,
        IReadOnlySet<Register> liveAfterTest,
        out bool isNegated)
    {
        isNegated = condition is LoweredNot;
        LoweredCondition Test = (condition is LoweredNot Negated) ? Negated.Condition : condition;
        return (call.Result != null) && call.Callee.IsReturningBool && !liveAfterTest.Contains(call.Result)
            && _function.Temporaries.Contains(call.Result, ReferenceEqualityComparer.Instance)
            && (Test is LoweredRangeTest { Min: 1, Max: 1 } Range) && ReferenceEquals(Range.Register, call.Result);
    }

    /* Jumps. */
    /* A "return": giving the KGVL function's value as the datapack function's own, or putting it into the returned
     * value register, and the outcome into its register in a branch's function of a loop using it, and returning
     * 1. */
    private void WriteReturn(LoweredReturn statement,
        LoweredStatement? previous,
        List<DatapackCommand> commands,
        WritingContext context)
    {
        if (context.IsValueReturned)
        {
            if (statement.HasValue)
            {
                CommandEmitter.EmitValueReturn(statement, previous, commands, _functions);
            }
            else
            {
                commands.Add(new ReturnValueCommand(ENDED));
            }
            return;
        }

        if (statement.IsConstant)
        {
            commands.Add(new ScoreChangeCommand(ScoreChange.Set, _function.ReturnedValue, statement.Constant));
        }
        else if (statement.HasValue)
        {
            commands.Add(new ScoreOperationCommand(_function.ReturnedValue, ScoreOperator.Assign, statement.Value!));
        }
        if (context.IsSignalling && (context.Loop?.UsesOutcome == true))
        {
            commands.Add(new ScoreChangeCommand(ScoreChange.Set, _function.Outcome, LEFT));
        }
        commands.Add(new ReturnValueCommand(LEFT));
    }

    /* A "break": "return 0" in its loop's round, and in a branch's function, "return 1", after putting 0 into the
     * outcome register when the loop uses it. */
    private List<DatapackCommand> GetBreak(WritingContext context)
    {
        LoopWriting Loop = context.Loop ?? throw new InvalidOperationException("A \"break\" is written outside its "
            + "loop.");
        if (context.IsLoopRound)
        {
            return new() { new ReturnValueCommand(ENDED) };
        }
        CheckSignalling(context, Loop);
        List<DatapackCommand> Commands = new();
        if (Loop.UsesOutcome)
        {
            Commands.Add(new ScoreChangeCommand(ScoreChange.Set, _function.Outcome, ENDED));
        }
        Commands.Add(new ReturnValueCommand(LEFT));
        return Commands;
    }

    /* A "continue": the next round started as the end of the body does in its loop's round, through a function of
     * its own when that takes more than one command; and in a branch's function, the next round started from a
     * function which then returns 1, or, when the loop uses the outcome register, started with what it returns
     * stored there, then "return 1". */
    private List<DatapackCommand> GetContinue(WritingContext context)
    {
        LoopWriting Loop = context.Loop ?? throw new InvalidOperationException("A \"continue\" is written outside "
            + "its loop.");
        if (context.IsLoopRound)
        {
            return new() { GetStepCall(Loop) };
        }
        CheckSignalling(context, Loop);
        if (!Loop.UsesOutcome)
        {
            if (Loop.Continuation == null)
            {
                Loop.Continuation = Make(STEP_ORIGIN);
                Loop.Continuation.Commands.AddRange(GetStep(Loop, false, LEFT));
                if (!IsReturning(Loop.Continuation.Commands[^1]))
                {
                    Loop.Continuation.Commands.Add(new ReturnValueCommand(LEFT));
                }
            }
            return new() { new ReturnRunCommand(new FunctionCommand(Loop.Continuation)) };
        }
        return new()
        {
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, _function.Outcome),
                new FunctionCommand(GetStepFunction(Loop))),
            new ReturnValueCommand(LEFT)
        };
    }

    /* What a function runs when a branch's function it called returned 1: in a branch's function, "return 1"; in a
     * loop's round, "return 0" when its body cannot return, as the branch ended the round, and otherwise "return
     * 1", or the outcome register's value when the loop uses it; and in the KGVL function's own, the value
     * returned. */
    private DatapackCommand GetLeaving(WritingContext context)
    {
        if (context.IsSignalling)
        {
            return new ReturnValueCommand(LEFT);
        }
        if (context.IsLoopRound)
        {
            LoopWriting Loop = context.Loop!;
            if (!Loop.CanReturn)
            {
                return new ReturnValueCommand(ENDED);
            }
            return Loop.UsesOutcome ? new ReturnRunCommand(new ScoreGetCommand(_function.Outcome))
                : new ReturnValueCommand(LEFT);
        }
        if (context.IsValueReturned)
        {
            return GetValueReturned();
        }
        throw new InvalidOperationException("Code which never leaves calls a branch's function which leaves.");
    }

    /* What a function runs when a loop it started returned from the KGVL function, the value in the returned value
     * register: in a branch's function, "return 1", through a function putting 1 into the outcome register first
     * when its loop uses it; in a loop's round, "return 1"; and in the KGVL function's own, the value returned. */
    private DatapackCommand GetLoopReturned(WritingContext context)
    {
        if (context.IsSignalling)
        {
            if (context.Loop?.UsesOutcome != true)
            {
                return new ReturnValueCommand(LEFT);
            }
            if (_returnedFromLoop == null)
            {
                _returnedFromLoop = Make(RETURNED_ORIGIN);
                _returnedFromLoop.Commands.Add(new ScoreChangeCommand(ScoreChange.Set, _function.Outcome, LEFT));
                _returnedFromLoop.Commands.Add(new ReturnValueCommand(LEFT));
            }
            return new ReturnRunCommand(new FunctionCommand(_returnedFromLoop));
        }
        if (context.IsLoopRound)
        {
            return new ReturnValueCommand(LEFT);
        }
        if (context.IsValueReturned)
        {
            return GetValueReturned();
        }
        throw new InvalidOperationException("Code which never leaves starts a loop which returns.");
    }

    /* The KGVL function's own datapack function returning the value a branch's function or a loop put into the
     * returned value register, or returning for a function returning nothing. */
    private DatapackCommand GetValueReturned()
    {
        return _function.IsReturningValue ? new ReturnRunCommand(new ScoreGetCommand(_function.ReturnedValue))
            : new ReturnValueCommand(ENDED);
    }

    /* Whether a datapack function's value is read where it ends, rather than nothing reading it. */
    private bool IsValueRead(WritingContext context)
    {
        return context.IsSignalling || (context.IsLoopRound && context.Loop!.CanReturn)
            || (context.IsValueReturned && _function.IsReturningValue);
    }

    /* Branches. */
    /* An "if", whose condition's clauses are those given when a call is tested in its place. */
    private void WriteIf(LoweredIf statement,
        List<DatapackCommand> commands,
        WritingContext context,
        bool isTail,
        FunctionConditionClause? testedCall)
    {
        List<List<ExecuteClause>> AllOfs = (testedCall != null) ? new() { new() { testedCall } }
            : CommandEmitter.GetAllOfs(statement.Condition, false);
        PathEnds ThenEnds = PathAnalysis.GetEnds(statement.Then);
        PathEnds ElseEnds = PathAnalysis.GetEnds(statement.Else);
        bool HasThen = statement.Then.Statements.Count > 0;
        bool HasElse = statement.Else.Statements.Count > 0;

        if (!HasElse)
        {
            if (HasThen)
            {
                WriteBranch(AllOfs, statement.Then.Statements, ThenEnds, commands, context);
            }
            else if (testedCall != null)
            {
                commands.Add(new FunctionCommand(testedCall.Function));
            }
            return;
        }
        if (!HasThen && ((testedCall != null) || statement.Condition.IsSingleTest))
        {
            List<List<ExecuteClause>> Negated = (testedCall != null)
                ? new() { new() { new FunctionConditionClause((testedCall.Test == ExecuteTest.If)
                    ? ExecuteTest.Unless : ExecuteTest.If, testedCall.Function) } }
                : CommandEmitter.GetAllOfs(statement.Condition, true);
            WriteBranch(Negated, statement.Else.Statements, ElseEnds, commands, context);
            return;
        }

        PathEnds Ends = ThenEnds | ElseEnds;
        if ((testedCall == null) && (!isTail || IsValueRead(context)) && TryWriteEach(statement, AllOfs, commands))
        {
            return;
        }
        if (isTail || !Ends.HasFlag(PathEnds.End))
        {
            WriteChoice(AllOfs, statement, commands, context);
        }
        else if (Ends == PathEnds.End)
        {
            DatapackFunction Choice = Make(CHOICE_ORIGIN);
            WriteChoice(AllOfs, statement, Choice.Commands, context.ForCodeNotLeaving());
            commands.Add(new FunctionCommand(Choice));
        }
        else
        {
            DatapackFunction Choice = Make(CHOICE_ORIGIN);
            WriteChoice(AllOfs, statement, Choice.Commands, context.ForSignalling());
            commands.Add(new ExecuteCommand(new FunctionConditionClause(ExecuteTest.If, Choice),
                GetLeaving(context)));
        }
    }

    /* An "if" with one branch, which ends where the code after it goes on. */
    private void WriteBranch(List<List<ExecuteClause>> allOfs,
        IReadOnlyList<LoweredStatement> branch,
        PathEnds ends,
        List<DatapackCommand> commands,
        WritingContext context)
    {
        if (!ends.HasFlag(PathEnds.End))
        {
            DatapackCommand? One = TryWriteOne(branch, context, true);
            DatapackCommand Leave = ((One != null) && IsReturning(One)) ? One
                : new ReturnRunCommand(new FunctionCommand(MakeWith(branch, context, BRANCH_ORIGIN)));
            commands.AddRange(allOfs.Select(allOf => Guard(allOf, Leave)));
            return;
        }
        if (allOfs.Count > 1)
        {
            bool IsLeaving = ends != PathEnds.End;
            DatapackFunction Choice = Make(CHOICE_ORIGIN);
            WritingContext Inside = IsLeaving ? context.ForSignalling() : context.ForCodeNotLeaving();
            DatapackCommand Then = GetReturningBranch(branch, ends, Inside);
            Choice.Commands.AddRange(allOfs.Select(allOf => Guard(allOf, Then)));
            commands.Add(IsLeaving ? new ExecuteCommand(new FunctionConditionClause(ExecuteTest.If, Choice),
                GetLeaving(context)) : new FunctionCommand(Choice));
            return;
        }
        if (ends == PathEnds.End)
        {
            WritingContext Inside = context.ForCodeNotLeaving();
            DatapackCommand Run = TryWriteOne(branch, Inside, false)
                ?? new FunctionCommand(MakeWith(branch, Inside, BRANCH_ORIGIN));
            commands.Add(Guard(allOfs[0], Run));
            return;
        }

        DatapackCommand? Inline = TryWriteOne(branch, context, false);
        if (Inline != null)
        {
            commands.Add(Guard(allOfs[0], Inline));
            return;
        }
        DatapackFunction Branch = MakeWith(branch, context.ForSignalling(), BRANCH_ORIGIN);
        commands.Add(new ExecuteCommand(allOfs[0].Append(new FunctionConditionClause(ExecuteTest.If, Branch)),
            GetLeaving(context)));
    }

    /* An "if" and "else" whose branches are one command each, both only giving the same register a value, written
     * as the else branch's command, then the then branch's under each all-of of the condition, when the condition
     * and the then branch read nothing the else branch's command changes; false, writing nothing, otherwise. As
     * neither the condition nor the then branch reads the register, the then branch's command gives it the same
     * value however many all-ofs pass. */
    private bool TryWriteEach(LoweredIf statement, List<List<ExecuteClause>> allOfs, List<DatapackCommand> commands)
    {
        if ((statement.Then.Statements.Count != 1) || (statement.Else.Statements.Count != 1))
        {
            return false;
        }
        LoweredStatement Then = statement.Then.Statements[0];
        LoweredStatement Else = statement.Else.Statements[0];
        if (!IsOnlyGivingValue(Then) || !IsOnlyGivingValue(Else))
        {
            return false;
        }
        Register Target = Then.Writes.Single();
        if (!ReferenceEquals(Else.Writes.Single(), Target)
            || statement.Condition.Reads.Contains(Target, ReferenceEqualityComparer.Instance)
            || Then.Reads.Contains(Target, ReferenceEqualityComparer.Instance))
        {
            return false;
        }

        CommandEmitter.EmitStatement(Else, commands, _functions);
        List<DatapackCommand> ThenCommands = new();
        CommandEmitter.EmitStatement(Then, ThenCommands, _functions);
        commands.AddRange(allOfs.Select(allOf => Guard(allOf, ThenCommands[0])));
        return true;
    }

    /* An "if" with an "else", written where nothing follows it: a line running the then branch and returning for
     * each all-of of the condition, then the else branch. */
    private void WriteChoice(List<List<ExecuteClause>> allOfs,
        LoweredIf statement,
        List<DatapackCommand> commands,
        WritingContext context)
    {
        DatapackCommand Then = GetReturningBranch(statement.Then.Statements, PathAnalysis.GetEnds(statement.Then),
            context);
        commands.AddRange(allOfs.Select(allOf => Guard(allOf, Then)));
        WriteBlock(statement.Else.Statements, commands, context, true);
    }

    /* The command a line runs a branch with when it then returns, as the code after it is not to run: the branch's
     * own command when it never reaches its end and is one command ending the function, or it run by "return run",
     * in a function of its own written as the code around it; for a branch reaching its end, "return 0" when it is
     * empty, its one command run by "return run" where nothing reads the function's value, and otherwise a function
     * of its own run by "return run", written as a branch's function called with "if function" is, which ends
     * without a "return" when the branch reaches its end, so that "if function" takes it as 0, and which returns 1
     * where the branch leaves: so a branch which only reaches its end gives no value where one is read, as an "if"
     * and "else" ending it, written in that form, does not either. */
    private DatapackCommand GetReturningBranch(IReadOnlyList<LoweredStatement> branch,
        PathEnds ends,
        WritingContext context)
    {
        if (branch.Count == 0)
        {
            return new ReturnValueCommand(ENDED);
        }
        if (!ends.HasFlag(PathEnds.End))
        {
            DatapackCommand? One = TryWriteOne(branch, context, true);
            return ((One != null) && IsReturning(One)) ? One
                : new ReturnRunCommand(new FunctionCommand(MakeWith(branch, context, BRANCH_ORIGIN)));
        }
        if (ends == PathEnds.End)
        {
            if (IsValueRead(context))
            {
                return new ReturnRunCommand(new FunctionCommand(MakeWith(branch, context.ForSignalling(),
                    BRANCH_ORIGIN)));
            }
            WritingContext Inside = context.ForCodeNotLeaving();
            return new ReturnRunCommand(TryWriteOne(branch, Inside, true)
                ?? new FunctionCommand(MakeWith(branch, Inside, BRANCH_ORIGIN)));
        }
        if (context.IsSignalling || !IsValueRead(context))
        {
            return new ReturnRunCommand(new FunctionCommand(MakeWith(branch, context.ForSignalling(),
                BRANCH_ORIGIN)));
        }
        throw new InvalidOperationException("A branch which leaves on some paths is written last in a function "
            + "whose value is read and which does not signal, where reaching its end would give a value.");
    }

    /* Loops. */
    /* A loop: its function, written using the outcome register when a "break" or a "continue" in a branch's
     * function of a body which can return needs it, the first time the loop is written, and started from the code
     * around it. */
    private void WriteLoop(LoweredLoop loop, List<DatapackCommand> commands, WritingContext context)
    {
        if (!_loops.TryGetValue(loop, out LoopWriting? Writing))
        {
            bool CanBodyReturn = PathAnalysis.GetEnds(loop.Body).HasFlag(PathEnds.Return);
            Writing = new(loop, Make(LOOP_ORIGIN), CanBodyReturn, false);
            WriteRound(Writing);
            if (Writing.NeedsOutcome)
            {
                Writing = new(loop, Make(LOOP_ORIGIN), CanBodyReturn, true);
                WriteRound(Writing);
            }
            _loops.Add(loop, Writing);
        }

        commands.Add(Writing.CanReturn ? new ExecuteCommand(new FunctionConditionClause(ExecuteTest.If,
            Writing.Round), GetLoopReturned(context)) : new FunctionCommand(Writing.Round));
    }

    /* A loop's round: for a loop testing first, its condition's test; the body; and, when the body can reach its
     * end, the next round started. */
    private void WriteRound(LoopWriting loop)
    {
        List<DatapackCommand> Commands = loop.Round.Commands;
        if (loop.Loop.IsTestedFirst)
        {
            WriteTest(loop, Commands, ENDED);
        }
        bool CanBodyEnd = PathAnalysis.CanReachEnd(loop.Loop.Body);
        WriteBlock(loop.Loop.Body.Statements, Commands, WritingContext.ForRound(loop), !CanBodyEnd);
        if (CanBodyEnd)
        {
            Commands.AddRange(GetStep(loop, false, ENDED));
        }
    }

    /* The statements working out a loop's condition, then a line returning the value given for each all-of of the
     * condition failing, none for a condition which is always true. */
    private void WriteTest(LoopWriting loop, List<DatapackCommand> commands, int endedValue)
    {
        LoweredLoop Loop = loop.Loop;
        IReadOnlyList<LoweredStatement> Statements = Loop.ConditionBlock.Statements;
        WritingContext Inside = WritingContext.ForRound(loop).ForCodeNotLeaving();
        if (Loop.Condition == null)
        {
            WriteBlock(Statements, commands, Inside, false);
            return;
        }

        List<List<ExecuteClause>> Failing;
        if ((Statements.Count > 0) && (Statements[^1] is LoweredCall Call)
            && IsTestOfCall(Call, Loop.Condition, _liveness.GetLiveAfterTest(Loop), out bool IsNegatedCall))
        {
            WriteBlock(Statements.Take(Statements.Count - 1).ToList(), commands, Inside, false);
            CommandEmitter.EmitArguments(Call, commands, _functions);
            Failing = new() { new() { new FunctionConditionClause(
                IsNegatedCall ? ExecuteTest.If : ExecuteTest.Unless,
                CommandEmitter.GetFunction(Call.Callee, _functions)) } };
        }
        else
        {
            WriteBlock(Statements, commands, Inside, false);
            Failing = CommandEmitter.GetAllOfs(Loop.Condition, true);
        }
        commands.AddRange(Failing.Select(allOf => Guard(allOf, new ReturnValueCommand(endedValue))));
    }

    /* The commands starting a loop's next round as the end of its body does: its iterators, a "do"'s test, which
     * returns the value given when the loop ends, and the call of the round, by "return run" when it ends the round
     * or the loop's body can return; at the end of the body of a "do" which cannot return, whose round's value
     * nothing reads, the call is run under the condition instead, when the condition is one all-of. A "do" running
     * once ends with the statements working out its condition, returning the value given when that ends the
     * round. */
    private List<DatapackCommand> GetStep(LoopWriting loop, bool isEndingRound, int endedValue)
    {
        List<DatapackCommand> Commands = new();
        WritingContext Inside = WritingContext.ForRound(loop).ForCodeNotLeaving();
        WriteBlock(loop.Loop.Iterators.Statements, Commands, Inside, false);
        if (!loop.Loop.IsTestedFirst && !isEndingRound && !loop.CanReturn
            && TryWriteRepeat(loop, Commands, Inside))
        {
            return Commands;
        }
        if (!loop.Loop.IsTestedFirst && (loop.Loop.Condition == null) && !loop.Loop.IsEndless)
        {
            WriteBlock(loop.Loop.ConditionBlock.Statements, Commands, Inside, false);
            if (isEndingRound)
            {
                Commands.Add(new ReturnValueCommand(endedValue));
            }
            return Commands;
        }
        if (!loop.Loop.IsTestedFirst)
        {
            WriteTest(loop, Commands, endedValue);
        }
        DatapackCommand Call = new FunctionCommand(loop.Round);
        Commands.Add((isEndingRound || loop.CanReturn) ? new ReturnRunCommand(Call) : Call);
        return Commands;
    }

    /* Writes the statements working out a "do"'s condition, then the call of its next round under the condition,
     * when the condition is one all-of or a call of a bool function tested right away; false, writing nothing,
     * otherwise. */
    private bool TryWriteRepeat(LoopWriting loop, List<DatapackCommand> commands, WritingContext context)
    {
        LoweredLoop Loop = loop.Loop;
        if (Loop.Condition == null)
        {
            return false;
        }
        IReadOnlyList<LoweredStatement> Statements = Loop.ConditionBlock.Statements;
        List<List<ExecuteClause>> Passing;
        if ((Statements.Count > 0) && (Statements[^1] is LoweredCall Call)
            && IsTestOfCall(Call, Loop.Condition, _liveness.GetLiveAfterTest(Loop), out bool IsNegatedCall))
        {
            WriteBlock(Statements.Take(Statements.Count - 1).ToList(), commands, context, false);
            CommandEmitter.EmitArguments(Call, commands, _functions);
            Passing = new() { new() { new FunctionConditionClause(
                IsNegatedCall ? ExecuteTest.Unless : ExecuteTest.If,
                CommandEmitter.GetFunction(Call.Callee, _functions)) } };
        }
        else
        {
            Passing = CommandEmitter.GetAllOfs(Loop.Condition, false);
            if (Passing.Count != 1)
            {
                return false;
            }
            WriteBlock(Statements, commands, context, false);
        }
        commands.Add(Guard(Passing[0], new FunctionCommand(loop.Round)));
        return true;
    }

    /* The one command starting a loop's next round from its round, ending the round: its step when that is one
     * command ending the function, and otherwise a call of the function starting it, by "return run". */
    private DatapackCommand GetStepCall(LoopWriting loop)
    {
        List<DatapackCommand> Step = GetStep(loop, true, ENDED);
        return ((Step.Count == 1) && IsReturning(Step[0])) ? Step[0]
            : new ReturnRunCommand(new FunctionCommand(GetStepFunction(loop)));
    }

    /* The function whose call starts a loop's next round, ending the round, which returns what the rounds it starts
     * return: the round's own when starting it is all the step does, and otherwise a function running the step,
     * made when first needed. */
    private DatapackFunction GetStepFunction(LoopWriting loop)
    {
        List<DatapackCommand> Step = GetStep(loop, true, ENDED);
        if ((Step.Count == 1) && (Step[0] is ReturnRunCommand { Command: FunctionCommand Call }))
        {
            return Call.Function;
        }
        if (loop.Step == null)
        {
            loop.Step = Make(STEP_ORIGIN);
            loop.Step.Commands.AddRange(Step);
        }
        return loop.Step;
    }
}
