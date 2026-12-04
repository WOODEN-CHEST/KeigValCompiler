namespace KeigValCompiler.Datapack.Commands;

/* "say <message>": sends a message to every player and the server's log. The game reads the message as written
 * only when it is 1 to 256 characters long, holds no selector, which the names it selects would replace, and ends
 * the line as a function's file keeps it, so any other message is refused. A longer text is sent as several
 * messages, a command for each line it is cut into, so that each line costs what one command does. */
internal sealed class SayCommand : DatapackCommand
{
    // Static fields.
    /* Where a text too long for one message is cut, which neither line keeps. */
    private const char WORD_SEPARATOR = ' ';


    // Internal fields.
    internal string Message { get; private init; }


    // Constructors.
    internal SayCommand(string message)
    {
        ArgumentNullException.ThrowIfNull(message, nameof(message));
        if ((message.Length == 0) || (message.Length > CommandSyntax.MAX_MESSAGE_LENGTH))
        {
            throw new ArgumentException($"\"{message}\" is not from 1 to {CommandSyntax.MAX_MESSAGE_LENGTH} "
                + "characters long, as the game reads a message.", nameof(message));
        }
        CheckNoSelector(message, nameof(message));
        CheckLineText(message, true, nameof(message));
        Message = message;
    }


    // Internal static methods.
    /* The commands sending a text, in order: the text as one message when the game reads it as one, and otherwise
     * a message for each line of at most MAX_MESSAGE_LENGTH characters it is cut into, each cut at the last space
     * which leaves a line of that length or less, the space dropped, or, where there is none but at the line's
     * start, after MAX_MESSAGE_LENGTH characters, or one fewer where that would part a surrogate pair. A text the
     * game would not read as written is refused as a message is, its selectors looked for before it is cut, so that
     * no cut can hide one. */
    internal static List<SayCommand> CreateLines(string text)
    {
        ArgumentNullException.ThrowIfNull(text, nameof(text));
        CheckNoSelector(text, nameof(text));

        List<SayCommand> Lines = new();
        string Remaining = text;
        while (Remaining.Length > CommandSyntax.MAX_MESSAGE_LENGTH)
        {
            int Space = Remaining.LastIndexOf(WORD_SEPARATOR, CommandSyntax.MAX_MESSAGE_LENGTH);
            if (Space > 0)
            {
                Lines.Add(new(Remaining[..Space]));
                Remaining = Remaining[(Space + 1)..];
                continue;
            }
            int Cut = char.IsSurrogatePair(Remaining[CommandSyntax.MAX_MESSAGE_LENGTH - 1],
                Remaining[CommandSyntax.MAX_MESSAGE_LENGTH]) ? CommandSyntax.MAX_MESSAGE_LENGTH - 1
                : CommandSyntax.MAX_MESSAGE_LENGTH;
            Lines.Add(new(Remaining[..Cut]));
            Remaining = Remaining[Cut..];
        }
        Lines.Add(new(Remaining));
        return Lines;
    }


    // Private static methods.
    /* Refuses a text holding a selector, SELECTOR_START followed by one of SELECTOR_KINDS. */
    private static void CheckNoSelector(string text, string parameterName)
    {
        for (int Index = 0; Index < (text.Length - 1); Index++)
        {
            if ((text[Index] == CommandSyntax.SELECTOR_START)
                && CommandSyntax.SELECTOR_KINDS.Contains(text[Index + 1]))
            {
                throw new ArgumentException($"\"{text}\" holds a selector, which the names it selects would "
                    + "replace.", parameterName);
            }
        }
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SAY, Message);
    }
}
