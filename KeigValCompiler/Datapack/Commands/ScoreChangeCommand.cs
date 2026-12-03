using System.Globalization;
using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "scoreboard players set|add|remove <score> <number>": sets a register's score to a number, or adds or removes
 * one. The game adds and removes only numbers from 0 up, so a negative one is refused there. */
internal sealed class ScoreChangeCommand : DatapackCommand
{
    // Internal fields.
    internal ScoreChange Change { get; private init; }
    internal Register Target { get; private init; }
    internal int Value { get; private init; }


    // Constructors.
    internal ScoreChangeCommand(ScoreChange change, Register target, int value)
    {
        if ((change != ScoreChange.Set) && (value < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value,
                "The game adds and removes only numbers from 0 up.");
        }
        Change = change;
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Value = value;
    }


    // Private static methods.
    private static string GetWord(ScoreChange change)
    {
        return change switch
        {
            ScoreChange.Set => CommandSyntax.SET,
            ScoreChange.Add => CommandSyntax.ADD,
            ScoreChange.Remove => CommandSyntax.REMOVE,
            _ => throw new InvalidOperationException($"{change} is not a change of a score.")
        };
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCOREBOARD, CommandSyntax.PLAYERS,
            GetWord(Change), WriteScore(Target, names), Value.ToString(CultureInfo.InvariantCulture));
    }
}
