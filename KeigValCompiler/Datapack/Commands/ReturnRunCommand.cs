namespace KeigValCompiler.Datapack.Commands;

/* "return run <command>": ends the function before running a command, whose result the function returns, so
 * that "return run function ..." is a tail call. A macro line is a line of its own, which no command runs. */
internal sealed class ReturnRunCommand : DatapackCommand
{
    // Internal fields.
    internal DatapackCommand Command { get; private init; }


    // Constructors.
    internal ReturnRunCommand(DatapackCommand command)
    {
        ArgumentNullException.ThrowIfNull(command, nameof(command));
        if (command is MacroLineCommand)
        {
            throw new ArgumentException("A macro line is a line of its own, which no command runs.",
                nameof(command));
        }
        Command = command;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.RETURN, CommandSyntax.RUN,
            Command.Write(names));
    }
}
