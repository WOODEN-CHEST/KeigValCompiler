using System.Globalization;
using KeigValCompiler.Datapack;
using KeigValCompiler.Datapack.Commands;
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
 * With the limit handled, the load tag runs a start, a middle and an end function, each of which first does nothing
 * more when Stopped holds the build's identifier:
 * - the start function removes another build's Stopped and StoppedBy, saves the game rule
 *   max_command_sequence_length unless a run which did not end left it saved, sets the rule to the project's limit,
 *   which the functions after it in the tag run with, prepares what the start function above does, the objective of
 *   the completion flag included, and last sets the flag to 0;
 * - the middle function runs Main's, which can return early, then sets the flag to 1, which a run the limit stops
 *   never reaches;
 * - the end function first restores the rule from what was saved, by a macro function which fails, changing
 *   nothing, when nothing is, so that the fewest of its commands run before it under the project's limit; then,
 *   when the flag is still 0, it says the uncaught exception and marks the datapack stopped for good; and last it
 *   runs the cleanup, which removes every objective and every root of the storage the program uses, but the mark.
 * The admin functions act on it: status answers the operator with the state and returns it; resume removes the mark
 * and schedules the load tag's three functions for the next tick, in their order; stop and kill each clear those
 * schedules, restore the rule when it is saved, run the cleanup and leave the mark, naming which of them stopped
 * it, stop ending the program as kill does, since no program handles the event it would raise; and uninstall does
 * the same but removes the mark. All but status say what they did. The texts name the datapack by its namespace,
 * which, unlike the project's name, can hold no selector. */
internal sealed class RuntimeWriter
{
    // Static fields.
    /* What the runtime's functions are made from, as messages and the tests name them. */
    private const string START_ORIGIN = "the start of the load operation";
    private const string MIDDLE_ORIGIN = "the middle of the load operation";
    private const string END_ORIGIN = "the end of the load operation";
    private const string CRASH_ORIGIN = "the load operation stopped by the command limit";
    private const string CLEANUP_ORIGIN = "the removal of the datapack's data";
    private const string RESTORE_ORIGIN = "the restoring of the command limit";
    private const string HALT_ORIGIN = "the ending of the program by an operator";
    private const string ADMIN_ORIGIN_PREFIX = "the admin function ";
    private const string FLAG_DEBUG_NAME = "the load operation's completion flag";

    /* What status returns: the datapack stopped for good, or not running. */
    private const int STATUS_STOPPED = 2;
    private const int STATUS_ENDED = 0;

    /* The uncaught exception of a load operation reaching the limit, and what stop and kill leave in StoppedBy. */
    private const string LIMIT_REACHED = "CommandSequenceLengthLimitReached";
    private const string STOPPED_BY_STOP = "stop";
    private const string STOPPED_BY_KILL = "kill";

    /* The texts of the runtime's messages: {0} is the namespace, or the limit in the crash's text, and a message
     * naming the admin function resume names it between a text and the one ending it. */
    private const string CRASH_TEXT = "Unhandled exception. " + LIMIT_REACHED + ": the datapack reached its limit "
        + "of {0} commands in one operation, and has stopped. Run \"function ";
    private const string CRASH_TEXT_END = "\" to start it again.";
    private const string RESUME_TEXT = "{0}: resumed. Its load operation runs again at the next tick.";
    private const string STOP_TEXT = "{0}: stopped. It stays stopped until \"function ";
    private const string KILL_TEXT = "{0}: killed. It stays stopped until \"function ";
    private const string STOPPED_TEXT_END = "\" runs.";
    private const string UNINSTALL_TEXT = "{0}: uninstalled. Nothing of it is left in the world, and its files can "
        + "be deleted.";
    private const string STATUS_STOPPED_TEXT = "{0}: stopped by ";
    private const string STATUS_ENDED_TEXT = "{0}: ended, build ";
    private const string STATUS_BUILD_TEXT = ", build ";

    /* The ticks a scheduled function runs after, the next tick's. */
    private const int NEXT_TICK = 1;


    // Private fields.
    private readonly string _nameSpace;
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
    private static string Format(string text, object value)
    {
        return string.Format(CultureInfo.InvariantCulture, text, value);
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


    // Private methods.
    /* What the start function prepares: each register's objective removed, then added, the constants set, and the
     * stack emptied when the commands use it. */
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
        DatapackFunction End = new(END_ORIGIN);
        DatapackFunction Crash = new(CRASH_ORIGIN);
        DatapackFunction Cleanup = new(CLEANUP_ORIGIN);
        DatapackFunction Restore = new(RESTORE_ORIGIN, true);
        DatapackFunction Halt = new(HALT_ORIGIN);
        DatapackFunction Status = CreateAdmin(DatapackSyntax.ADMIN_STATUS);
        DatapackFunction Resume = CreateAdmin(DatapackSyntax.ADMIN_RESUME);
        DatapackFunction Stop = CreateAdmin(DatapackSyntax.ADMIN_STOP);
        DatapackFunction Kill = CreateAdmin(DatapackSyntax.ADMIN_KILL);
        DatapackFunction Uninstall = CreateAdmin(DatapackSyntax.ADMIN_UNINSTALL);
        StoragePlace Stopped = new(_stoppedKey);
        StoragePlace StoppedBy = new(_stoppedByKey);
        StoragePlace SavedLimit = new(_savedLimitKey);

        Start.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(0)));
        Start.Commands.Add(new DataRemoveCommand(Stopped));
        Start.Commands.Add(new DataRemoveCommand(StoppedBy));
        Start.Commands.Add(new ExecuteCommand(new ExecuteClause[]
        {
            new DataConditionClause(ExecuteTest.Unless, SavedLimit),
            new StoreStorageClause(StoreKind.Result, SavedLimit, 1)
        }, new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, null)));
        Start.Commands.Add(new GameruleCommand(CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, _commandLimit));
        Start.Commands.AddRange(GetPreparation(Registers, uses.StorageRoots));
        Start.Commands.Add(new ScoreChangeCommand(ScoreChange.Set, Flag, 0));

        Middle.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(0)));
        Middle.Commands.Add(new FunctionCommand(main));
        Middle.Commands.Add(new ScoreChangeCommand(ScoreChange.Set, Flag, 1));

        End.Commands.Add(CreateStoppedCheck(new ReturnValueCommand(0)));
        End.Commands.AddRange(CreateRestoring(Restore));
        End.Commands.Add(new ExecuteCommand(new ScoreMatchesClause(ExecuteTest.If, Flag, ScoreRange.Exactly(0)),
            new FunctionCommand(Crash)));
        End.Commands.Add(new FunctionCommand(Cleanup));

        Crash.Commands.Add(new SayCommand(SayPart.FromText(Format(CRASH_TEXT, _commandLimit)),
            SayPart.FromFunction(Resume), SayPart.FromText(CRASH_TEXT_END)));
        Crash.Commands.AddRange(CreateMark(LIMIT_REACHED));

        Cleanup.Commands.AddRange(GetRemoval(Registers, uses.StorageRoots));

        string SetRule = string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.GAMERULE,
            CommandSyntax.RULE_MAX_COMMAND_SEQUENCE_LENGTH, string.Empty);
        Restore.Commands.Add(new MacroLineCommand(MacroLinePart.FromText(SetRule),
            MacroLinePart.FromArgument(_savedLimitKey)));

        Halt.Commands.AddRange(new[] { Start, Middle, End }.Select(
            function => new ScheduleClearCommand(function)));
        Halt.Commands.AddRange(CreateRestoring(Restore));
        Halt.Commands.Add(new FunctionCommand(Cleanup));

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
        Resume.Commands.AddRange(new[] { Start, Middle, End }.Select(
            function => new ScheduleFunctionCommand(function, NEXT_TICK)));
        Resume.Commands.Add(new SayCommand(Format(RESUME_TEXT, _nameSpace)));

        Stop.Commands.Add(new FunctionCommand(Halt));
        Stop.Commands.AddRange(CreateMark(STOPPED_BY_STOP));
        Stop.Commands.Add(new SayCommand(SayPart.FromText(Format(STOP_TEXT, _nameSpace)),
            SayPart.FromFunction(Resume), SayPart.FromText(STOPPED_TEXT_END)));

        Kill.Commands.Add(new FunctionCommand(Halt));
        Kill.Commands.AddRange(CreateMark(STOPPED_BY_KILL));
        Kill.Commands.Add(new SayCommand(SayPart.FromText(Format(KILL_TEXT, _nameSpace)),
            SayPart.FromFunction(Resume), SayPart.FromText(STOPPED_TEXT_END)));

        Uninstall.Commands.Add(new FunctionCommand(Halt));
        Uninstall.Commands.Add(new DataRemoveCommand(Stopped));
        Uninstall.Commands.Add(new DataRemoveCommand(StoppedBy));
        Uninstall.Commands.Add(new SayCommand(Format(UNINSTALL_TEXT, _nameSpace)));

        model.Functions.Insert(0, Start);
        model.Functions.AddRange(new[]
        {
            Middle, End, Crash, Cleanup, Restore, Halt, Status, Resume, Stop, Kill, Uninstall
        });
        model.LoadFunctions.AddRange(new[] { Start, Middle, End });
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
