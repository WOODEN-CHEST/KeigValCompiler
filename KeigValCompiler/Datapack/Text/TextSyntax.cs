namespace KeigValCompiler.Datapack.Text;

/* The keys Java 26.3 reads a text component's NBT by, read from the game's codecs, the names of its colours, and
 * what SNBT writes strings and booleans with, escapes included. As KGVL.cs does for KGVL's own syntax, this holds
 * every one of them, so that none is written where it is used. */
internal static class TextSyntax
{
    // Static fields.
    /* What a component is: its text, the key of a translated text with the arguments and the fallback text, or
     * the key of a key binding. The game's "type" key, naming the kind, may be left out, as it is here. */
    internal const string KEY_TEXT = "text";
    internal const string KEY_TRANSLATE = "translate";
    internal const string KEY_WITH = "with";
    internal const string KEY_FALLBACK = "fallback";
    internal const string KEY_KEYBIND = "keybind";

    /* What is read when the command sending a component runs: a score, by the score holder's name and the
     * objective, under KEY_SCORE; and the tag at an NBT path of a storage, by the storage's identifier, which
     * KEY_INTERPRET set reads as a component rather than showing it as SNBT. */
    internal const string KEY_SCORE = "score";
    internal const string KEY_NAME = "name";
    internal const string KEY_OBJECTIVE = "objective";
    internal const string KEY_STORAGE = "storage";
    internal const string KEY_NBT = "nbt";
    internal const string KEY_INTERPRET = "interpret";

    /* Style. */
    internal const string KEY_COLOR = "color";
    internal const string KEY_BOLD = "bold";
    internal const string KEY_ITALIC = "italic";
    internal const string KEY_UNDERLINED = "underlined";
    internal const string KEY_STRIKETHROUGH = "strikethrough";
    internal const string KEY_OBFUSCATED = "obfuscated";
    internal const string KEY_INSERTION = "insertion";

    /* The parts of a component. */
    internal const string KEY_EXTRA = "extra";

    /* SNBT. */
    internal const char COMPOUND_START = '{';
    internal const char COMPOUND_END = '}';
    internal const char LIST_START = '[';
    internal const char LIST_END = ']';
    internal const char KEY_SEPARATOR = ':';
    internal const char ELEMENT_SEPARATOR = ',';
    internal const char DOUBLE_QUOTE = '"';
    internal const char SINGLE_QUOTE = '\'';
    internal const char ESCAPE = '\\';
    internal const string TRUE_TEXT = "true";
    internal const string FALSE_TEXT = "false";

    /* SnbtGrammar.escapeControlCharacters' escapes, each written after ESCAPE: the usual ones for these, and
     * HEX_ESCAPE_PREFIX with two lowercase hexadecimal digits for every other character below FIRST_PRINTABLE, a
     * space. */
    internal static IReadOnlyDictionary<char, string> ControlEscapes { get; } = new Dictionary<char, string>
    {
        ['\b'] = "b", ['\t'] = "t", ['\n'] = "n", ['\f'] = "f", ['\r'] = "r"
    };
    internal const string HEX_ESCAPE_PREFIX = "x";
    internal const string HEX_ESCAPE_FORMAT = "x2";
    internal const char FIRST_PRINTABLE = ' ';

    /* The game's 16 named colours, as Java 26.3's TextColor names them, in the game's order, with the colour each
     * is, as 0xRRGGBB. A colour which is one of them is written as its name. */
    internal static IReadOnlyList<(string Name, int Rgb)> NamedColors { get; } = new[]
    {
        ("black", 0x000000), ("dark_blue", 0x0000AA), ("dark_green", 0x00AA00), ("dark_aqua", 0x00AAAA),
        ("dark_red", 0xAA0000), ("dark_purple", 0xAA00AA), ("gold", 0xFFAA00), ("gray", 0xAAAAAA),
        ("dark_gray", 0x555555), ("blue", 0x5555FF), ("green", 0x55FF55), ("aqua", 0x55FFFF), ("red", 0xFF5555),
        ("light_purple", 0xFF55FF), ("yellow", 0xFFFF55), ("white", 0xFFFFFF)
    };

    /* A colour which is none of the game's named ones is written as '#' and its six hexadecimal digits, which the
     * game writes in upper case. */
    internal const string CUSTOM_COLOR_PREFIX = "#";
    internal const string CUSTOM_COLOR_FORMAT = "X6";
}
