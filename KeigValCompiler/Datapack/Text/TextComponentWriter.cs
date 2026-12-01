using System.Globalization;
using System.Text;

namespace KeigValCompiler.Datapack.Text;

/* Writes a text component as SNBT, as Java 26.3's text component codec reads it: a component of plain text with no
 * style and no parts as its text alone, a string; one which only joins its parts, as "+" makes one, as a list of an
 * empty string and its parts, which the game reads as the first component with the others as its parts; and any
 * other as a compound of its content's keys, its style's, and its parts under "extra". A colour is its name when it
 * is one of the game's named ones, and '#' with six hexadecimal digits otherwise. Strings are quoted and escaped as
 * the game's own StringTag.quoteAndEscape does it, so that the game reads back the same text. */
internal sealed class TextComponentWriter
{
    // Static fields.
    /* SnbtGrammar.escapeControlCharacters' escapes: the usual ones for these, and "\x" with two lowercase
     * hexadecimal digits for every other character below a space. */
    private static readonly IReadOnlyDictionary<char, string> _controlEscapes = new Dictionary<char, string>
    {
        ['\b'] = "b", ['\t'] = "t", ['\n'] = "n", ['\f'] = "f", ['\r'] = "r"
    };
    private const string HEX_ESCAPE_PREFIX = "x";
    private const string HEX_ESCAPE_FORMAT = "x2";
    private const char FIRST_PRINTABLE = ' ';
    private const char NO_QUOTE = '\0';


    // Private fields.
    private readonly StringBuilder _text = new();


    // Internal static methods.
    internal static string Write(TextComponentValue component)
    {
        ArgumentNullException.ThrowIfNull(component, nameof(component));

        TextComponentWriter Writer = new();
        Writer.AppendComponent(component);
        return Writer._text.ToString();
    }


    // Private methods.
    private void AppendComponent(TextComponentValue component)
    {
        bool IsPlain = (component.Kind == TextContentKind.Text) && component.Style.IsEmpty;
        if (IsPlain && (component.Parts.Count == 0))
        {
            AppendQuoted(component.Content);
            return;
        }
        if (IsPlain && (component.Content.Length == 0))
        {
            _text.Append(TextSyntax.LIST_START);
            AppendQuoted(string.Empty);
            foreach (TextComponentValue Part in component.Parts)
            {
                _text.Append(TextSyntax.ELEMENT_SEPARATOR);
                AppendComponent(Part);
            }
            _text.Append(TextSyntax.LIST_END);
            return;
        }

        _text.Append(TextSyntax.COMPOUND_START);
        bool IsFirst = true;
        switch (component.Kind)
        {
            case TextContentKind.Text:
                AppendKey(TextSyntax.KEY_TEXT, ref IsFirst);
                AppendQuoted(component.Content);
                break;

            case TextContentKind.Translatable:
                AppendKey(TextSyntax.KEY_TRANSLATE, ref IsFirst);
                AppendQuoted(component.Content);
                if (component.Arguments.Count > 0)
                {
                    AppendKey(TextSyntax.KEY_WITH, ref IsFirst);
                    AppendList(component.Arguments);
                }
                if (component.Fallback != null)
                {
                    AppendKey(TextSyntax.KEY_FALLBACK, ref IsFirst);
                    AppendQuoted(component.Fallback);
                }
                break;

            case TextContentKind.Keybind:
                AppendKey(TextSyntax.KEY_KEYBIND, ref IsFirst);
                AppendQuoted(component.Content);
                break;
        }
        AppendStyle(component.Style, ref IsFirst);
        if (component.Parts.Count > 0)
        {
            AppendKey(TextSyntax.KEY_EXTRA, ref IsFirst);
            AppendList(component.Parts);
        }
        _text.Append(TextSyntax.COMPOUND_END);
    }

    private void AppendStyle(TextStyle style, ref bool isFirst)
    {
        if (style.Color != null)
        {
            AppendKey(TextSyntax.KEY_COLOR, ref isFirst);
            AppendQuoted(style.Color.Name ?? (TextSyntax.CUSTOM_COLOR_PREFIX
                + style.Color.Rgb.ToString(TextSyntax.CUSTOM_COLOR_FORMAT, CultureInfo.InvariantCulture)));
        }
        AppendBoolean(TextSyntax.KEY_BOLD, style.IsBold, ref isFirst);
        AppendBoolean(TextSyntax.KEY_ITALIC, style.IsItalic, ref isFirst);
        AppendBoolean(TextSyntax.KEY_UNDERLINED, style.IsUnderlined, ref isFirst);
        AppendBoolean(TextSyntax.KEY_STRIKETHROUGH, style.IsStrikethrough, ref isFirst);
        AppendBoolean(TextSyntax.KEY_OBFUSCATED, style.IsObfuscated, ref isFirst);
        if (style.Insertion != null)
        {
            AppendKey(TextSyntax.KEY_INSERTION, ref isFirst);
            AppendQuoted(style.Insertion);
        }
    }

    private void AppendBoolean(string key, bool? value, ref bool isFirst)
    {
        if (value != null)
        {
            AppendKey(key, ref isFirst);
            _text.Append(value.Value ? TextSyntax.TRUE_TEXT : TextSyntax.FALSE_TEXT);
        }
    }

    private void AppendList(IReadOnlyList<TextComponentValue> components)
    {
        _text.Append(TextSyntax.LIST_START);
        for (int Index = 0; Index < components.Count; Index++)
        {
            if (Index > 0)
            {
                _text.Append(TextSyntax.ELEMENT_SEPARATOR);
            }
            AppendComponent(components[Index]);
        }
        _text.Append(TextSyntax.LIST_END);
    }

    /* A key of a compound, which every one here may be written unquoted, after a separator unless it is the
     * first. */
    private void AppendKey(string key, ref bool isFirst)
    {
        if (!isFirst)
        {
            _text.Append(TextSyntax.ELEMENT_SEPARATOR);
        }
        isFirst = false;
        _text.Append(key).Append(TextSyntax.KEY_SEPARATOR);
    }

    /* A string quoted as the game quotes one: with double quotes, unless the first quote in the text is a double
     * one, then single quotes, the quote used and backslashes escaped with a backslash, and control characters by
     * SnbtGrammar's escapes. */
    private void AppendQuoted(string text)
    {
        int QuotePosition = _text.Length;
        _text.Append(TextSyntax.DOUBLE_QUOTE);
        char Quote = NO_QUOTE;
        foreach (char Character in text)
        {
            if (Character == TextSyntax.ESCAPE)
            {
                _text.Append(TextSyntax.ESCAPE).Append(TextSyntax.ESCAPE);
            }
            else if ((Character == TextSyntax.DOUBLE_QUOTE) || (Character == TextSyntax.SINGLE_QUOTE))
            {
                if (Quote == NO_QUOTE)
                {
                    Quote = (Character == TextSyntax.DOUBLE_QUOTE) ? TextSyntax.SINGLE_QUOTE
                        : TextSyntax.DOUBLE_QUOTE;
                }
                if (Character == Quote)
                {
                    _text.Append(TextSyntax.ESCAPE);
                }
                _text.Append(Character);
            }
            else if (_controlEscapes.TryGetValue(Character, out string? Escape))
            {
                _text.Append(TextSyntax.ESCAPE).Append(Escape);
            }
            else if (Character < FIRST_PRINTABLE)
            {
                _text.Append(TextSyntax.ESCAPE).Append(HEX_ESCAPE_PREFIX)
                    .Append(((int)Character).ToString(HEX_ESCAPE_FORMAT, CultureInfo.InvariantCulture));
            }
            else
            {
                _text.Append(Character);
            }
        }
        Quote = (Quote == NO_QUOTE) ? TextSyntax.DOUBLE_QUOTE : Quote;
        _text[QuotePosition] = Quote;
        _text.Append(Quote);
    }
}
