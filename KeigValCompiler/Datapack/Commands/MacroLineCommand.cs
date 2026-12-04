using System.Text;
using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* A macro line, of a macro function: '$', then a command whose text holds "$(<name>)" for each argument it reads,
 * which the game replaces with the argument's value as text before reading the command. Its text is the game's
 * words as they are written, and only its arguments are named through the resolver. The game refuses a macro line
 * with no argument, so one is refused here, as is text which would start an argument of its own, start the
 * command with a space or a control character, or break or end the line as a function's file does not keep it.
 * A macro line is a line of its own, which no other command runs. What it costs of the command quota is only known
 * when it is given, for a line which becomes the same kind of command whatever its arguments are, as one setting a
 * game rule to a saved value does. */
internal sealed class MacroLineCommand : DatapackCommand
{
    // Internal fields.
    internal IReadOnlyList<MacroLinePart> Parts => _parts;

    /* The most the command the line becomes can cost, or null when it is not known. */
    internal long? MostCost { get; private init; }


    // Private fields.
    private readonly MacroLinePart[] _parts;


    // Constructors.
    /* A line whose cost is not known, as one whose arguments may make any command. */
    internal MacroLineCommand(params MacroLinePart[] parts) : this(null, parts) { }

    /* A line whose command costs at most what is given, whatever its arguments are. */
    internal MacroLineCommand(long? mostCost, params MacroLinePart[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts, nameof(parts));
        if (mostCost != null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(mostCost.Value, nameof(mostCost));
        }
        MostCost = mostCost;
        _parts = parts.ToArray();
        if (_parts.Contains(null))
        {
            throw new ArgumentNullException(nameof(parts));
        }
        if (_parts.All(part => part.Argument == null))
        {
            throw new ArgumentException("A macro line has to hold an argument, as the game refuses one with none.",
                nameof(parts));
        }

        /* The runs of text around the arguments, the first one starting the command and the last one ending the
         * line. */
        List<string> Runs = new() { string.Empty };
        foreach (MacroLinePart Part in _parts)
        {
            if (Part.Text != null)
            {
                Runs[^1] += Part.Text;
            }
            else
            {
                Runs.Add(string.Empty);
            }
        }
        foreach (string Run in Runs)
        {
            CheckLineText(Run, false, nameof(parts));
            if (Run.Contains(CommandSyntax.MACRO_ARGUMENT_START))
            {
                throw new ArgumentException($"\"{Run}\" would start a macro argument of its own.", nameof(parts));
            }
        }
        CheckLineText(Runs[^1], true, nameof(parts));
        if ((Runs[0].Length != 0) && (Runs[0][0] <= CommandSyntax.LAST_TRIMMED))
        {
            throw new ArgumentException($"\"{Runs[0]}\" starts the command with a space or a control character, "
                + "where the game reads the command's name.", nameof(parts));
        }
    }


    // Inherited methods.
    /* What was given, or not known: the command is only known when it runs, and may call a function. */
    internal override long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        return MostCost;
    }

    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        StringBuilder Text = new();
        Text.Append(CommandSyntax.MACRO_LINE_START);
        foreach (MacroLinePart Part in _parts)
        {
            Text.Append(Part.Write(names));
        }
        return Text.ToString();
    }
}
