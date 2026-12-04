using System.Globalization;
using KeigValCompiler.Datapack;
using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Naming;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* Writes the runtime spec/runtime.md describes around a program's functions, into the model holding them, Main's
 * first: the functions the load tag runs, each a top-level execution of its own, and, when the command limit is
 * handled, what raises and restores it, the mark of a datapack stopped for good, and the admin functions.
 *
 * Without the limit handled, the load tag runs Main's function alone when its commands use no register and no
 * storage, and otherwise a start function, Main's, and an end function. The start function removes and adds the
 * objective of every register the commands use, since one which a run left behind when it did not end keeps its
 * scores, sets the constants the functions read, and empties the stack, which such a run can leave frames on; the
 * end function removes every objective, the stack and the compound of the texts messages read.
 *
 * With the limit handled, the load tag runs a start, a middle, a raising and an end function, each of which first
 * does nothing more when Stopped holds the build's identifier:
 * - the start function removes another build's Stopped and StoppedBy, saves the game rule
 *   max_command_sequence_length unless a run which did not end left it saved, sets the rule to the project's limit,
 *   which the functions after it in the tag run with, removes and adds the objective of the completion flag, and
 *   last sets the flag to 0, so that it does only what the world's own limit, under which it runs, cannot fail to
 *   allow, however large the program;
 * - the middle function, as spec/runtime.md's main load function, prepares what the start function above does for
 *   the program's own registers and storage, under the project's limit, then runs Main's, which can return early,
 *   then sets the flag to 1, which a run stopped by the limit, or by its queue of commands overflowing, never
 *   reaches;
 * - the raising function sets the rule to one more than the most the end function can cost of the command quota,
 *   which the end function then runs with, however large its cleanup is, but only when the world's own value is
 *   saved, so that the end function can always restore it: one more, as the game stops an execution whose quota is
 *   used up while the ends of its functions are still queued, logging it as stopped by the limit;
 * - the end function first restores the rule from what was saved, by a macro function which fails, changing
 *   nothing, when nothing is; then, when the flag is still 0, it says the uncaught exception and marks the datapack
 *   stopped for good; and last it runs the cleanup, which removes every objective and every root of the storage the
 *   program uses, but the mark.
 * The admin functions act on it: status answers the operator with the state and returns it; resume removes the mark,
 * clears what stop, kill and uninstall scheduled, and schedules the load tag's functions for the next tick, in their
 * order. Stop, kill and uninstall run under the world's own limit, which can be too small for the cleanup, so each
 * ends the program at once and schedules the rest of its work for the next tick, a top-level execution of its own:
 * it marks the datapack stopped for good, naming itself, clears the schedules of the load tag's functions and of
 * what any of the three scheduled, saves the rule as the start function does, raises it to one more than the most
 * that rest can cost, as the raising function does, though never lowering it, since all other code runs under it
 * until then, and schedules the rest. The rest restores the rule, runs the cleanup and, for uninstall, removes the
 * mark; stop ends the program as kill does, since no program handles the event it would raise. Resume says what it
 * did at once, and the other three when the rest has done it, as text known when compiling, cut into several "say"
 * lines when it is too long for one. The texts name the datapack by its namespace, which, unlike the project's name,
 * can hold no selector, and an admin function by the identifier operators type. */
internal sealed class RuntimeWriter
{
    // Static fields.
    /* What the runtime's functions are made from, as messages and the tests name them. */
    private const string START_ORIGIN = "the start of the load operation";
    private const string MIDDLE_ORIGIN = "the middle of the load operation";
    private const string RAISE_ORIGIN = "the raising of the command limit for the end of the load operation";
    private const string END_ORIGIN = "the end of the load operation";
    private const string CRASH_ORIGIN = "the load operation stopped before its end";
    private const string CLEANUP_ORIGIN = "the removal of the datapack's data";
    private const string RESTORE_ORIGIN = "the restoring of the command limit";
    private const string HALT_ORIGIN = "the ending of the program by an operator";
    private const string ADMIN_ORIGIN_PREFIX = "the admin function ";
    private const string FINISH_ORIGIN_SUFFIX = ", finished at the next tick";
    private const string FLAG_DEBUG_NAME = "the load operation's completion flag";
    private const string RULE_DEBUG_NAME = "the game rule max_command_sequence_length, read before it is raised";

    /* What status returns: the datapack stopped for good, or not running. */
    private const int STATUS_STOPPED = 2;
    private const int STATUS_ENDED = 0;

    /* The uncaught exception of a load operation stopped before its end, and what stop, kill and uninstall leave in
     * StoppedBy, uninstall only until the rest of its work removes the mark. */
    private const string LIMIT_REACHED = "CommandSequenceLengthLimitReached";
    private const string STOPPED_BY_STOP = "stop";
    private const string STOPPED_BY_KILL = "kill";
    private const string STOPPED_BY_UNINSTALL = "uninstall";

    /* The texts of the runtime's messages: {0} is the namespace, or the limit in the crash's text, and {1} the
     * identifier of the admin function resume. A top-level execution is stopped by the limit, or by its queue of
     * commands growing past 10,000,000, which the datapack cannot tell apart, so the crash's text names both. */
    private const string CRASH_TEXT = "Unhandled exception. " + LIMIT_REACHED + ": the datapack's operation was "
        + "stopped by its limit of {0} commands, or by more than 10,000,000 queued, as deep recursion queues them. "
        + "Run \"function {1}\" to start it again.";
    private const string RESUME_TEXT = "{0}: resumed. Its load operation runs again at the next tick.";
    private const string STOP_TEXT = "{0}: stopped. It stays stopped until \"function {1}\" runs.";
    private const string KILL_TEXT = "{0}: killed. It stays stopped until \"function {1}\" runs.";
    private const string UNINSTALL_TEXT = "{0}: uninstalled. Nothing of it is left in the world, and its files can "
        + "be deleted.";
    private const string STATUS_STOPPED_TEXT = "{0}: stopped by ";
    private const string STATUS_ENDED_TEXT = "{0}: ended, build ";
    private const string STATUS_BUILD_TEXT = ", build ";

    /* The ticks a scheduled function runs after, the next tick's. */
    private const int NEXT_TICK = 1;

    /* What the line of the macro function restoring the rule costs of the command quota: the one "gamerule" it
     * becomes. */
    private const long RULE_SET_COST = 1;


    // Private fields.
    private readonly string _nameSpace;
    private readonly string _resumeName;
    private readonly int _commandLimit;
    private readonly ConstantPool _constants;
    private readonly MessageTextPlaces _textPlaces;
    private readonly StorageKey _stackKey = StorageKey.CreateFixed(DatapackSyntax.STACK_KEY);
    private readonly StorageKey _savedLimitKey = StorageKey.CreateFixed(DatapackSyntax.SAVED_LIMIT_KEY);
    private readonly StorageKey _stoppedKey = StorageKey.CreateFixed(DatapackSyntax.STOPPED_KEY);
    private readonly StorageKey _stoppedByKey = StorageKey.CreateFixed(DatapackSyntax.STOPPED_BY_KEY);


    // Constructors.
    /* The runtime of a project of a namespace and a command limit, whose program's constants and places of the texts
     * of messages are these. */
    internal RuntimeWriter(string nameSpace, int commandLimit, ConstantPool constants, MessageTextPlaces textPlaces)
    {
        _nameSpace = nameSpace ?? throw new ArgumentNullException(nameof(nameSpace));
        _resumeName = DatapackNames.GetAdminFunction(nameSpace, DatapackSyntax.ADMIN_RESUME);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(commandLimit, nameof(commandLimit));
        _commandLimit = commandLimit;
        _constants = constants ?? throw new ArgumentNullException(nameof(constants));
        _textPlaces = textPlaces ?? throw new ArgumentNullException(nameof(textPlaces));
    }


    // Internal methods.
    /* Adds the runtime to a model holding the program's functions, Main's given, with the limit handled or not. */
    internal void Write(DatapackModel model, DatapackFunction main, bool isLimitHandled)
    {
        ArgumentNullException.ThrowIfNull(model, nameof(model));
        ArgumentNullException.ThrowIfNull(main, nameof(main));

        DatapackUses Uses = new(model);
        if (Uses.StorageRoots.Any(root => !root.Equals(_stackKey) && !root.Equals(_textPlaces.Root)))
        {
            throw new NotImplementedException("The datapack's commands keep data in its storage outside the stack "
                + "and the compound of messages' texts, which the load operation's start and end functions do not "
                + "prepare and remove.");
        }
        if (isLimitHandled)
        {
            WriteHandled(model, main, Uses);
            return;
        }
        if ((Uses.Registers.Count == 0) && (Uses.StorageRoots.Count == 0))
        {
            model.LoadFunctions.Add(main);
            return;
        }

        DatapackFunction Start = new(START_ORIGIN);
        DatapackFunction End = new(END_ORIGIN);
        Start.Commands.AddRange(GetPreparation(Uses.Registers, Uses.StorageRoots));
        End.Commands.AddRange(GetRemoval(Uses.Registers, Uses.StorageRoots));
        model.Functions.Insert(0, Start);
        model.Functions.Add(End);
        model.LoadFunctions.AddRange(new[] { Start, main, End });
    }


    // Private static methods.
    private static string Format(string text, params object[] values)
    {
        return string.Format(CultureInfo.InvariantCulture, text, values);
    }

    private static DatapackFunction CreateAdmin(string name)
    {
        return DatapackFunction.CreateAdmin(name, ADMIN_ORIGIN_PREFIX + name);
    }

    /* Each register's objective removed. */
    private static IEnumerable<DatapackCommand> GetObjectiveRemoval(IEnumerable<Register> registers)
    {
        return registers.Select(register => new ObjectiveRemoveCommand(register));
    }

    /* Each register's objective and each root of the storage removed. */
    private static IEnumerable<DatapackCommand> GetRemoval(IEnumerable<Register> registers,
        IEnumerable<StorageKey> roots)
    {
        return GetObjectiveRemoval(registers).Concat(roots.Select(root => new DataRemoveCommand(new StoragePlace(
            root))));
    }

    /* One more than the most any of the functions can cost of the command quota, which a top-level execution of
     * any of them then has whole: one more, as the game stops an execution whose quota is used up while the ends of
     * its functions are still queued, logging it as stopped by the limit. */
    private static int GetRaisedQuota(params DatapackFunction[] functions)
    {
        CommandQuotaBound Bound = new();
        long Most = functions.Max(function => Bound.GetMostCost(function) ?? throw new InvalidOperationException(
            $"\"{function.Origin}\" has no bound of what it costs of the command quota."));
        return (int)Math.Min(Most + 1, int.MaxValue);
    }

    /* The rule raised to a quota, but never lowered, as all other code runs under it until what it is raised for
     * runs: an objective added for the rule's value, "execute if score <holder> <objective> matches ..<quota - 1>
     * run gamerule max_command_sequence_length <quota>", and the objective removed again. */
    private static IEnumerable<DatapackCommand> CreateRaising(int quota)
    {
        Register Rule = new(RULE_DEBUG_NAME);
        return new DatapackCommand[]
        {
            new ObjectiveAddCommand(Rule),
            new ExecuteCommand(new StoreScoreClause(StoreKind.Result, Rule), new GameruleCommand(
                CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null)),
            new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.If, Rule, ScoreRange.AtMost(quota - 1)),
                new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, quota)),
            new ObjectiveRemoveCommand(Rule)
        };
    }


    // Private methods.
    /* What the program needs prepared before Main runs, by the start function, or by the middle function when the
     * limit is handled: each register's objective removed, then added, the constants set, and the stack emptied
     * when the commands use it. */
    private IEnumerable<DatapackCommand> GetPreparation(IEnumerable<Register> registers,
        IEnumerable<StorageKey> roots)
    {
        List<DatapackCommand> Commands = new();
        foreach (Register Used in registers)
        {
            Commands.Add(new ObjectiveRemoveCommand(Used));
            Commands.Add(new ObjectiveAddCommand(Used));
        }
        foreach ((int Value, Register Holder) in _constants.Constants)
        {
            Commands.Add(new ScoreChangeCommand(ScoreChange.Set, Holder, Value));
        }
        if (roots.Contains(_stackKey))
        {
            Commands.Add(new DataModifyValueCommand(new StoragePlace(_stackKey), DataModification.Set,
                new NbtList()));
        }
        return Commands;
    }

    /* "execute if data storage <main> {Stopped:<the build's identifier>} run return 0", which ends a function of
     * the runtime when the datapack is stopped for good. */
    private DatapackCommand CreateStoppedCheck(DatapackCommand whenStopped)
    {
        return new ExecuteCommand(new DataConditionClause(ExecuteTest.If, _stoppedKey, new NbtBuildId()),
            whenStopped);
    }

    /* The runtime of a program whose load operation handles the limit, as the type's comment describes it. */
    private void WriteHandled(DatapackModel model, DatapackFunction main, DatapackUses uses)
    {
        Register Flag = new(FLAG_DEBUG_NAME);
        List<Register> Registers = uses.Registers.Append(Flag).ToList();
        DatapackFunction Start = new(START_ORIGIN);
        DatapackFunction Middle = new(MIDDLE_ORIGIN);
        DatapackFunction Raise = new(RAISE_ORIGIN);
        DatapackFunction End = new(END_ORIGIN);
        DatapackFunction Crash = new(CRASH_ORIGIN);
        DatapackFunction Cleanup = new(CLEANUP_ORIGIN);
        DatapackFunction Restore = new(RESTORE_ORIGIN, true);
        DatapackFunction[] LoadFunctions = { Start, Middle, Raise, End };

        Start.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(0)));
        Start.Commands.Add(new DataRemoveCommand(new StoragePlace(_stoppedKey)));
        Start.Commands.Add(new DataRemoveCommand(new StoragePlace(_stoppedByKey)));
        Start.Commands.Add(CreateSaving());
        Start.Commands.Add(new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, _commandLimit));
        Start.Commands.Add(new ObjectiveRemoveCommand(Flag));
        Start.Commands.Add(new ObjectiveAddCommand(Flag));
        Start.Commands.Add(new ScoreChangeCommand(ScoreChange.Set, Flag, 0));

        Middle.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(0)));
        Middle.Commands.AddRange(GetPreparation(uses.Registers, uses.StorageRoots));
        Middle.Commands.Add(new FunctionCommand(main));
        Middle.Commands.Add(new ScoreChangeCommand(ScoreChange.Set, Flag, 1));

        End.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(0)));
        End.Commands.AddRange(CreateRestoring(Restore));
        End.Commands.Add(new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.If, Flag, ScoreRange.Exactly(0)),
            new FunctionCommand(Crash)));
        End.Commands.Add(new FunctionCommand(Cleanup));

        Crash.Commands.AddRange(SayCommand.CreateLines(Format(CRASH_TEXT, _commandLimit, _resumeName)));
        Crash.Commands.AddRange(CreateMark(LIMIT_REACHED));

        Cleanup.Commands.AddRange(GetRemoval(Registers, uses.StorageRoots));

        string SetRule = string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.GAMERULE,
            CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, string.Empty);
        Restore.Commands.Add(new MacroLineCommand(RULE_SET_COST, MacroLinePart.FromText(SetRule),
            MacroLinePart.FromArgument(_savedLimitKey)));

        Raise.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(0)));
        Raise.Commands.Add(new ExecuteCommand(new DataConditionClause(ExecuteTest.If, new StoragePlace(
            _savedLimitKey)), new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH,
            GetRaisedQuota(End))));

        model.Functions.Insert(0, Start);
        model.Functions.AddRange(new[] { Middle, Raise, End, Crash, Cleanup, Restore });
        model.LoadFunctions.AddRange(LoadFunctions);
        WriteAdmin(model, LoadFunctions, Cleanup, Restore);
    }

    /* The admin functions of a program whose load operation, made of these functions, handles the limit, and the
     * functions they run and schedule, as the type's comment describes them. */
    private void WriteAdmin(DatapackModel model, DatapackFunction[] loadFunctions, DatapackFunction cleanup,
        DatapackFunction restore)
    {
        DatapackFunction Status = CreateAdmin(DatapackSyntax.ADMIN_STATUS);
        DatapackFunction Resume = CreateAdmin(DatapackSyntax.ADMIN_RESUME);
        DatapackFunction Stop = CreateAdmin(DatapackSyntax.ADMIN_STOP);
        DatapackFunction Kill = CreateAdmin(DatapackSyntax.ADMIN_KILL);
        DatapackFunction Uninstall = CreateAdmin(DatapackSyntax.ADMIN_UNINSTALL);
        DatapackFunction Halt = new(HALT_ORIGIN);
        DatapackFunction StopFinish = CreateFinish(Stop, restore, cleanup);
        DatapackFunction KillFinish = CreateFinish(Kill, restore, cleanup);
        DatapackFunction UninstallFinish = CreateFinish(Uninstall, restore, cleanup);
        DatapackFunction[] Finishes = { StopFinish, KillFinish, UninstallFinish };
        StoragePlace Stopped = new(_stoppedKey);
        StoragePlace StoppedBy = new(_stoppedByKey);

        StopFinish.Commands.AddRange(SayCommand.CreateLines(Format(STOP_TEXT, _nameSpace, _resumeName)));
        KillFinish.Commands.AddRange(SayCommand.CreateLines(Format(KILL_TEXT, _nameSpace, _resumeName)));
        UninstallFinish.Commands.Add(new DataRemoveCommand(Stopped));
        UninstallFinish.Commands.Add(new DataRemoveCommand(StoppedBy));
        UninstallFinish.Commands.AddRange(SayCommand.CreateLines(Format(UNINSTALL_TEXT, _nameSpace)));

        Halt.Commands.AddRange(loadFunctions.Concat(Finishes).Select(function => new ScheduleClearCommand(
            function)));
        Halt.Commands.Add(CreateSaving());
        Halt.Commands.AddRange(CreateRaising(GetRaisedQuota(Finishes)));

        AddHalting(Stop, STOPPED_BY_STOP, Halt, StopFinish);
        AddHalting(Kill, STOPPED_BY_KILL, Halt, KillFinish);
        AddHalting(Uninstall, STOPPED_BY_UNINSTALL, Halt, UninstallFinish);

        TextComponentValue StoppedText = new[]
        {
            TextComponentValue.PlainText(Format(STATUS_STOPPED_TEXT, _nameSpace)),
            TextComponentValue.StoredAt(StoppedBy), TextComponentValue.PlainText(STATUS_BUILD_TEXT),
            TextComponentValue.BuildId()
        }.Aggregate(TextComponentValue.Join);
        Status.Commands.Add(CreateStoppedCheck(new TellrawCommand(CommandSyntax.SELECTOR_SELF, StoppedText)));
        Status.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(STATUS_STOPPED)));
        Status.Commands.Add(new TellrawCommand(CommandSyntax.SELECTOR_SELF, TextComponentValue.Join(
            TextComponentValue.PlainText(Format(STATUS_ENDED_TEXT, _nameSpace)), TextComponentValue.BuildId())));
        Status.Commands.Add(new ReturnValueCommand(STATUS_ENDED));

        Resume.Commands.Add(new DataRemoveCommand(Stopped));
        Resume.Commands.Add(new DataRemoveCommand(StoppedBy));
        Resume.Commands.AddRange(Finishes.Select(function => new ScheduleClearCommand(function)));
        Resume.Commands.AddRange(loadFunctions.Select(function => new ScheduleFunctionCommand(function,
            NEXT_TICK)));
        Resume.Commands.AddRange(SayCommand.CreateLines(Format(RESUME_TEXT, _nameSpace)));

        model.Functions.AddRange(new[]
        {
            Halt, StopFinish, KillFinish, UninstallFinish, Status, Resume, Stop, Kill, Uninstall
        });
    }

    /* "execute unless data storage <main> SavedMaxSequenceLength store result storage <main>
     * SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length": the rule saved, unless a run which did
     * not end left it saved, so that the value kept is the one the world had before any run changed it. */
    private DatapackCommand CreateSaving()
    {
        StoragePlace SavedLimit = new(_savedLimitKey);
        return new ExecuteCommand(new ExecuteClause[]
        {
            new DataConditionClause(ExecuteTest.Unless, SavedLimit),
            new StoreStorageClause(StoreKind.Result, SavedLimit, 1)
        }, new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null));
    }

    /* The function an admin function which ends the program schedules for the next tick, to do the rest of its work
     * under the raised rule: the rule restored, and the cleanup run, to which the caller adds what is the admin
     * function's own. */
    private DatapackFunction CreateFinish(DatapackFunction admin, DatapackFunction restore, DatapackFunction cleanup)
    {
        DatapackFunction Finish = new(ADMIN_ORIGIN_PREFIX + admin.AdminName + FINISH_ORIGIN_SUFFIX);
        Finish.Commands.AddRange(CreateRestoring(restore));
        Finish.Commands.Add(new FunctionCommand(cleanup));
        return Finish;
    }

    /* What an admin function which ends the program does at once: marks the datapack stopped for good, naming
     * itself, runs the function which halts the program and raises the rule, and schedules the rest of its work for
     * the next tick. */
    private void AddHalting(DatapackFunction admin, string stoppedBy, DatapackFunction halt,
        DatapackFunction finish)
    {
        admin.Commands.AddRange(CreateMark(stoppedBy));
        admin.Commands.Add(new FunctionCommand(halt));
        admin.Commands.Add(new ScheduleFunctionCommand(finish, NEXT_TICK));
    }

    /* The rule restored from SavedMaxSequenceLength by the macro function, which fails, changing nothing, when
     * nothing is saved, and what was saved removed. */
    private IEnumerable<DatapackCommand> CreateRestoring(DatapackFunction restore)
    {
        yield return new FunctionCommand(restore, null);
        yield return new DataRemoveCommand(new StoragePlace(_savedLimitKey));
    }

    /* The mark of the datapack stopped for good: Stopped set to the build's identifier, and StoppedBy to what
     * stopped it. */
    private IEnumerable<DatapackCommand> CreateMark(string stoppedBy)
    {
        yield return new DataModifyValueCommand(new StoragePlace(_stoppedKey), DataModification.Set,
            new NbtBuildId());
        yield return new DataModifyValueCommand(new StoragePlace(_stoppedByKey), DataModification.Set,
            new NbtString(stoppedBy));
    }
}
