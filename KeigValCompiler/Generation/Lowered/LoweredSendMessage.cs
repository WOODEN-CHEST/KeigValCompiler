using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Datapack.Text;

namespace KeigValCompiler.Generation.Lowered;

/* Sends a message to every player online, in the chat or above the hotbar, as the library's
 * MinecraftServer.SendMessage and SendActionBar do. The message is known when compiling but for its score parts,
 * which show registers' values as they are when it is sent, and its storage parts showing bools as their text: each
 * such bool is put into its place of the main storage as True or False right before the message is sent. The
 * statement reads every one of those registers. */
internal sealed class LoweredSendMessage : LoweredStatement
{
    // Internal fields.
    internal TextComponentValue Message { get; private init; }

    /* Whether the message is shown above the hotbar, rather than in the chat. */
    internal bool IsActionBar { get; private init; }

    /* The bools the message shows as their text, each with the place of the main storage it is put into, which a
     * storage part of the message reads. */
    internal IReadOnlyList<(StoragePlace Place, Register Value)> BoolTexts { get; private init; }

    internal override IEnumerable<Register> Reads => Message.ScoreRegisters
        .Concat(BoolTexts.Select(text => text.Value));
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();


    // Constructors.
    internal LoweredSendMessage(TextComponentValue message,
        bool isActionBar,
        IReadOnlyList<(StoragePlace Place, Register Value)> boolTexts)
    {
        Message = message ?? throw new ArgumentNullException(nameof(message));
        IsActionBar = isActionBar;
        BoolTexts = boolTexts ?? throw new ArgumentNullException(nameof(boolTexts));
    }
}
