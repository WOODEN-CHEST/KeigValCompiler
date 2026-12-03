using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "scoreboard players reset <score>": unsets a register's score, leaving the holder's scores in other objectives
 * as they are. */
internal sealed class ScoreResetCommand : DatapackCommand
{
    // Internal fields.
    internal Register Register { get; private init; }


    // Constructors.
    internal ScoreResetCommand(Register register)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCOREBOARD, CommandSyntax.PLAYERS,
            CommandSyntax.RESET, WriteScore(Register, names));
    }
}
