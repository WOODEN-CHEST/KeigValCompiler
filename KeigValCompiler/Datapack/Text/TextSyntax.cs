namespace KeigValCompiler.Datapack.Text;

/* The keys Java 26.3 reads a text component's NBT by, read from the game's codecs, and what SNBT writes strings
 * and booleans with. As KGVL.cs does for KGVL's own syntax, this holds every one of them, so that none is written
 * where it is used. */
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

    /* A colour which is none of the game's named ones is written as '#' and its six hexadecimal digits, which the
     * game writes in upper case. */
    internal const string CUSTOM_COLOR_PREFIX = "#";
    internal const string CUSTOM_COLOR_FORMAT = "X6";
}
