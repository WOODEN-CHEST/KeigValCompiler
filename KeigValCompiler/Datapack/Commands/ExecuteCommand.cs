using System.Text;
using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* "execute <clauses> [run <command>]": runs a command under its clauses, which apply in order: conditions, which
 * stop it when their test fails, and stores, which put its result into a score or the main storage. With no
 * command to run it only tests, and ends with a clause which an "execute" may end with, its result then that
 * clause's test. The command it runs is a model of its own, so "execute ... run return run ..." is three of them.
 * A macro line is a line of its own, which no command runs. */
internal sealed class ExecuteCommand : DatapackCommand
{
    // Internal fields.
    internal IReadOnlyList<ExecuteClause> Clauses => _clauses;

    /* What it runs, or null when it only tests. */
    internal DatapackCommand? Command { get; private init; }


    // Private fields.
    private readonly ExecuteClause[] _clauses;


    // Constructors.
    internal ExecuteCommand(ExecuteClause clause, DatapackCommand? command) : this(new[] { clause }, command) { }

    internal ExecuteCommand(IEnumerable<ExecuteClause> clauses, DatapackCommand? command)
    {
        ArgumentNullException.ThrowIfNull(clauses, nameof(clauses));
        _clauses = clauses.ToArray();
        if (_clauses.Contains(null))
        {
            throw new ArgumentNullException(nameof(clauses));
        }
        if (command is MacroLineCommand)
        {
            throw new ArgumentException("A macro line is a line of its own, which no command runs.",
                nameof(command));
        }
        if ((command == null) && ((_clauses.Length == 0) || !_clauses[^1].CanEndCommand))
        {
            throw new ArgumentException("An \"execute\" with no command to run has to end with a clause it may "
                + "end with, a test of a score or of the main storage.", nameof(command));
        }
        Command = command;
    }


    // Inherited methods.
    /* Each clause's cost, then the command's, as if every test passed. */
    internal override long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        long? Total = (Command == null) ? 0 : Command.GetMostCost(callCost);
        foreach (ExecuteClause Clause in _clauses)
        {
            Total += Clause.GetMostCost(callCost);
        }
        return Total;
    }

    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        StringBuilder Text = new(CommandSyntax.EXECUTE);
        foreach (ExecuteClause Clause in _clauses)
        {
            Text.Append(CommandSyntax.ARGUMENT_SEPARATOR).Append(Clause.Write(names));
        }
        if (Command != null)
        {
            Text.Append(CommandSyntax.ARGUMENT_SEPARATOR).Append(CommandSyntax.RUN)
                .Append(CommandSyntax.ARGUMENT_SEPARATOR).Append(Command.Write(names));
        }
        return Text.ToString();
    }
}
