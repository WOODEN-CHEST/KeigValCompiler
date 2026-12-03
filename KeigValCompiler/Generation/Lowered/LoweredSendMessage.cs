using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Text;

namespace KeigValCompiler.Generation.Lowered;

/* Sends a message known when compiling to every player online, in the chat or above the hotbar, as the library's
 * MinecraftServer.SendMessage and SendActionBar do. */
internal sealed class LoweredSendMessage : LoweredStatement
{
    // Internal fields.
    internal TextComponentValue Message { get; private init; }

    /* Whether the message is shown above the hotbar, rather than in the chat. */
    internal bool IsActionBar { get; private init; }

    internal override IEnumerable<Register> Reads => Array.Empty<Register>();
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();


    // Constructors.
    internal LoweredSendMessage(TextComponentValue message, bool isActionBar)
    {
        Message = message ?? throw new ArgumentNullException(nameof(message));
        IsActionBar = isActionBar;
    }
}
