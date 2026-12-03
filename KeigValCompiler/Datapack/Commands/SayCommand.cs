namespace KeigValCompiler.Datapack.Commands;

/* "say <message>": sends a message, known when compiling, to every player and the server's log. The game reads
 * the message as written only when it is 1 to 256 characters long, holds no selector, which the names it selects
 * would replace, and ends the line as a function's file keeps it, so any other message is refused. */
internal sealed class SayCommand : DatapackCommand
{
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
        for (int Index = 0; Index < (message.Length - 1); Index++)
        {
            if ((message[Index] == CommandSyntax.SELECTOR_START)
                && CommandSyntax.SELECTOR_KINDS.Contains(message[Index + 1]))
            {
                throw new ArgumentException($"\"{message}\" holds a selector, which the names it selects would "
                    + "replace.", nameof(message));
            }
        }
        CheckLineText(message, true, nameof(message));
        Message = message;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SAY, Message);
    }
}
