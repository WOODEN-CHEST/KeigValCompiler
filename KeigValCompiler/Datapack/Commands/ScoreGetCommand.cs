using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "scoreboard players get <score>": its result is a register's score. It fails when the score is not set. */
internal sealed class ScoreGetCommand : DatapackCommand
{
    // Internal fields.
    internal Register Register { get; private init; }


    // Constructors.
    internal ScoreGetCommand(Register register)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCOREBOARD, CommandSyntax.PLAYERS,
            CommandSyntax.GET, WriteScore(Register, names));
    }
}
