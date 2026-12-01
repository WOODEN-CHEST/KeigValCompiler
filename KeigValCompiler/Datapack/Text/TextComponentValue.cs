namespace KeigValCompiler.Datapack.Text;

/* A text component known when compiling, as the compiler works out one made only of values it knows, to write into
 * a command itself, as spec/text.md describes. It never changes; each change makes a new one. It shows plain text,
 * a translated text with its arguments and fallback text, or a key binding, has a style, and has parts after it,
 * which are as it is in every style they do not set. */
internal sealed record TextComponentValue(
    TextContentKind Kind,
    string Content,
    IReadOnlyList<TextComponentValue> Arguments,
    string? Fallback,
    TextStyle Style,
    IReadOnlyList<TextComponentValue> Parts)
{
    // Internal fields.
    /* Whether the component only joins its parts, as "+" makes one: no text, and no style of its own. */
    internal bool IsJoin => (Kind == TextContentKind.Text) && (Content.Length == 0) && Style.IsEmpty;


    // Internal static methods.
    internal static TextComponentValue PlainText(string text)
    {
        ArgumentNullException.ThrowIfNull(text, nameof(text));
        return new(TextContentKind.Text, text, Array.Empty<TextComponentValue>(), null, TextStyle.None,
            Array.Empty<TextComponentValue>());
    }

    internal static TextComponentValue Translatable(string key, IReadOnlyList<TextComponentValue> arguments)
    {
        ArgumentNullException.ThrowIfNull(key, nameof(key));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));
        return new(TextContentKind.Translatable, key, arguments, null, TextStyle.None,
            Array.Empty<TextComponentValue>());
    }

    internal static TextComponentValue Keybind(string key)
    {
        ArgumentNullException.ThrowIfNull(key, nameof(key));
        return new(TextContentKind.Keybind, key, Array.Empty<TextComponentValue>(), null, TextStyle.None,
            Array.Empty<TextComponentValue>());
    }

    /* Two components joined, each keeping its own style, as "+" joins them: a component with no text and no style
     * holding both as its parts. A component which only joins its parts gives them, rather than itself, so that
     * joining more gives one component holding them all. */
    internal static TextComponentValue Join(TextComponentValue first, TextComponentValue second)
    {
        ArgumentNullException.ThrowIfNull(first, nameof(first));
        ArgumentNullException.ThrowIfNull(second, nameof(second));

        IEnumerable<TextComponentValue> FirstParts = first.IsJoin ? first.Parts : new[] { first };
        IEnumerable<TextComponentValue> SecondParts = second.IsJoin ? second.Parts : new[] { second };
        return PlainText(string.Empty) with { Parts = FirstParts.Concat(SecondParts).ToArray() };
    }


    // Internal methods.
    /* This component with another after it as its last part, which is as this one is in every style it does not
     * set. */
    internal TextComponentValue WithPart(TextComponentValue part)
    {
        ArgumentNullException.ThrowIfNull(part, nameof(part));
        return this with { Parts = Parts.Append(part).ToArray() };
    }
}
