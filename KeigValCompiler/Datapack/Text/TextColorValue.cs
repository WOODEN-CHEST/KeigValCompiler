namespace KeigValCompiler.Datapack.Text;

/* A colour of text, as its red, green and blue amounts from 0 to 255 make it, held as 0xRRGGBB. The game's 16
 * named colours, as Java 26.3's TextColor names them, are written by name. */
internal sealed record TextColorValue(int Rgb)
{
    // Static fields.
    internal const int MAX_AMOUNT = 255;
    private const int RED_SHIFT = 16;
    private const int GREEN_SHIFT = 8;

    /* The named colours, in the game's order, with the names KGVL's TextColor gives them. */
    internal static IReadOnlyList<(string Name, string LibraryName, int Rgb)> NamedColors { get; } = new[]
    {
        ("black", "Black", 0x000000), ("dark_blue", "DarkBlue", 0x0000AA), ("dark_green", "DarkGreen", 0x00AA00),
        ("dark_aqua", "DarkAqua", 0x00AAAA), ("dark_red", "DarkRed", 0xAA0000),
        ("dark_purple", "DarkPurple", 0xAA00AA), ("gold", "Gold", 0xFFAA00), ("gray", "Gray", 0xAAAAAA),
        ("dark_gray", "DarkGray", 0x555555), ("blue", "Blue", 0x5555FF), ("green", "Green", 0x55FF55),
        ("aqua", "Aqua", 0x55FFFF), ("red", "Red", 0xFF5555), ("light_purple", "LightPurple", 0xFF55FF),
        ("yellow", "Yellow", 0xFFFF55), ("white", "White", 0xFFFFFF)
    };


    // Internal fields.
    internal int Red => (Rgb >> RED_SHIFT) & MAX_AMOUNT;
    internal int Green => (Rgb >> GREEN_SHIFT) & MAX_AMOUNT;
    internal int Blue => Rgb & MAX_AMOUNT;

    /* The game's name for the colour, when it is one of the named ones. */
    internal string? Name => NamedColors.Where(color => color.Rgb == Rgb).Select(color => color.Name)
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

    /* The named colour KGVL's TextColor gives a static property of this name, or null for none. */
    internal static TextColorValue? FromLibraryName(string libraryName)
    {
        ArgumentNullException.ThrowIfNull(libraryName, nameof(libraryName));
        return NamedColors.Where(color => color.LibraryName == libraryName)
            .Select(color => new TextColorValue(color.Rgb)).FirstOrDefault();
    }


    // Private static methods.
    private static void CheckAmount(int amount, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, MAX_AMOUNT, name);
    }
}
