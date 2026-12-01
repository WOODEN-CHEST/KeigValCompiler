namespace KeigValCompiler.Datapack.Text;

/* What a text component shows: plain text, a text the game translates by its key, or the key a key binding is
 * bound to. */
internal enum TextContentKind
{
    Text,
    Translatable,
    Keybind
}
