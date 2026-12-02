namespace KeigValCompiler.Datapack.Text;

/* A colour of text, as its red, green and blue amounts from 0 to 255 make it, held as 0xRRGGBB. The game's 16
 * named colours, as Java 26.3's TextColor names them, are written by name. */
internal sealed record TextColorValue(int Rgb)
{
    // Static fields.
    internal const int MAX_AMOUNT = 255;
    private const int RED_SHIFT = 16;
    private const int GREEN_SHIFT = 8;


    // Internal fields.
    internal int Red => (Rgb >> RED_SHIFT) & MAX_AMOUNT;
    internal int Green => (Rgb >> GREEN_SHIFT) & MAX_AMOUNT;
    internal int Blue => Rgb & MAX_AMOUNT;

    /* The game's name for the colour, when it is one of the named ones. */
    internal string? Name => TextSyntax.NamedColors.Where(color => color.Rgb == Rgb).Select(color => color.Name)
        .FirstOrDefault();


    // Internal static methods.
    /* A colour of amounts from 0 to 255 each. */
    internal static TextColorValue FromAmounts(int red, int green, int blue)
    {
        CheckAmount(red, nameof(red));
        CheckAmount(green, nameof(green));
        CheckAmount(blue, nameof(blue));
        return new((red << RED_SHIFT) | (green << GREEN_SHIFT) | blue);
    }


    // Private static methods.
    private static void CheckAmount(int amount, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, MAX_AMOUNT, name);
    }
}
