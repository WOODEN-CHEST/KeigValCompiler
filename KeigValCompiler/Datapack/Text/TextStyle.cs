namespace KeigValCompiler.Datapack.Text;

/* How a text component looks: its colour, its five decorations, and the text shift-clicking it inserts in the chat
 * box. Each is null when the component does not set it, and is then as its parent's is, as in the game. */
internal sealed record TextStyle(
    TextColorValue? Color,
    bool? IsBold,
    bool? IsItalic,
    bool? IsUnderlined,
    bool? IsStrikethrough,
    bool? IsObfuscated,
    string? Insertion)
{
    // Static fields.
    /* The style which sets nothing. */
    internal static TextStyle None { get; } = new(null, null, null, null, null, null, null);


    // Internal fields.
    internal bool IsEmpty => Equals(None);
}
