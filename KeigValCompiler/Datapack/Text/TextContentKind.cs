namespace KeigValCompiler.Datapack.Text;

/* What a text component shows: plain text, a text the game translates by its key, the key a key binding is bound
 * to, or what it reads when the command sending it runs: a register's score, as its digits, or the tag at a place of
 * the main storage, read as a component. */
internal enum TextContentKind
{
    Text,
    Translatable,
    Keybind,
    Score,
    Storage
}
