namespace KeigValCompiler.Datapack.Commands;

/* "say <message>": sends a message to every player and the server's log. The message is known when compiling but for
 * the names of the functions it names, which the resolver gives when the command is written. The game reads the
 * message as written only when it is 1 to 256 characters long, holds no selector, which the names it selects would
 * replace, and ends the line as a function's file keeps it, so any other message is refused: its text when the
 * command is made, an '@' which the name of a function after it would make a selector of included, and its length,
 * which the names add to, when it is written, by a MessageTooLongException. */
internal sealed class SayCommand : DatapackCommand
{
    // Internal fields.
    internal IReadOnlyList<SayPart> Parts => _parts;


    // Private fields.
    private readonly SayPart[] _parts;


    // Constructors.
    /* A message of text alone. */
    internal SayCommand(string message) : this(SayPart.FromText(message)) { }

    internal SayCommand(params SayPart[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts, nameof(parts));
        _parts = parts.ToArray();
        if (_parts.Contains(null))
        {
            throw new ArgumentNullException(nameof(parts));
        }

        /* The runs of text around the functions, the last one ending the line. */
        List<string> Runs = new() { string.Empty };
        foreach (SayPart Part in _parts)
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
        int TextLength = Runs.Sum(run => run.Length);
        if (((TextLength == 0) && (Runs.Count == 1)) || (TextLength > CommandSyntax.MAX_MESSAGE_LENGTH))
        {
            throw new ArgumentException($"\"{string.Concat(Runs)}\" is not from 1 to "
                + $"{CommandSyntax.MAX_MESSAGE_LENGTH} characters long, as the game reads a message.",
                nameof(parts));
        }
        for (int RunIndex = 0; RunIndex < Runs.Count; RunIndex++)
        {
            string Run = Runs[RunIndex];
            bool IsLast = RunIndex == (Runs.Count - 1);
            for (int Index = 0; Index < (Run.Length - 1); Index++)
            {
                if ((Run[Index] == CommandSyntax.SELECTOR_START)
                    && CommandSyntax.SELECTOR_KINDS.Contains(Run[Index + 1]))
                {
                    throw new ArgumentException($"\"{Run}\" holds a selector, which the names it selects would "
                        + "replace.", nameof(parts));
                }
            }
            if (!IsLast && Run.EndsWith(CommandSyntax.SELECTOR_START))
            {
                throw new ArgumentException($"\"{Run}\" ends in '{CommandSyntax.SELECTOR_START}', which the name of "
                    + "the function after it could make a selector of.", nameof(parts));
            }
            CheckLineText(Run, IsLast, nameof(parts));
        }
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        string Message = string.Concat(_parts.Select(part => part.Write(names)));
        if (Message.Length > CommandSyntax.MAX_MESSAGE_LENGTH)
        {
            throw new MessageTooLongException($"\"{Message}\" is {Message.Length} characters long with the names "
                + $"in it written, longer than the {CommandSyntax.MAX_MESSAGE_LENGTH} the game reads of a message.",
                Message.Length, CommandSyntax.MAX_MESSAGE_LENGTH);
        }
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SAY, Message);
    }
}
