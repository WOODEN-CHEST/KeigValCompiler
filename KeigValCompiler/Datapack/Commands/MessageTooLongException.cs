namespace KeigValCompiler.Datapack.Commands;

/* Thrown while a command sending a message is written, when the names the resolver gives make the message longer
 * than the game reads, as the names of functions can make the message of "say" longer than 256 characters: the
 * command is one the game reads, but not with the names the datapack is written with, which the writer reports. */
internal sealed class MessageTooLongException : Exception
{
    // Internal fields.
    /* How long the message is with its names written, and the most the game reads. */
    internal int Length { get; private init; }
    internal int MaxLength { get; private init; }


    // Constructors.
    internal MessageTooLongException(string message, int length, int maxLength) : base(message)
    {
        Length = length;
        MaxLength = maxLength;
    }
}
