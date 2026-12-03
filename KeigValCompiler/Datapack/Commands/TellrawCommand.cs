using KeigValCompiler.Datapack.Text;

namespace KeigValCompiler.Datapack.Commands;

/* "tellraw <targets> <message>": shows a text component in the chat of the players the target selects, as an
 * audience's SendMessage does. The message is written into the command itself, its score and storage parts naming
 * what they read when the command runs, for each player, through the resolver. */
internal sealed class TellrawCommand : DatapackCommand
{
    // Internal fields.
    internal string Target { get; private init; }
    internal TextComponentValue Message { get; private init; }


    // Constructors.
    internal TellrawCommand(string target, TextComponentValue message)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Message = message ?? throw new ArgumentNullException(nameof(message));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.TELLRAW, Target,
            TextComponentWriter.Write(Message, names));
    }
}
