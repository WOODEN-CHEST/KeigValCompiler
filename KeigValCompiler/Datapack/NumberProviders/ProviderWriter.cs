using System.Globalization;
using System.Text;

namespace KeigValCompiler.Datapack.NumberProviders;

/* Writes providers as text, in SNBT for a command or in JSON for a number provider file. In SNBT keys are not
 * quoted, and a value is quoted only when it could not be read otherwise, except score holders, which always
 * are, and a reference to a file, which is bare when it is a command's whole argument. A float is written with
 * its shortest round-trip digits in positional notation, such as 1000000000.0 rather than 1E+09, which both
 * formats read back as the same float, without relying on exponents. The one exception is a negative zero,
 * which SNBT reads as zero, and which FloatConstant therefore never holds. */
internal sealed class ProviderWriter
{
    // Static fields.
    private const string FLOAT_ROUND_TRIP_FORMAT = "R";
    private const string UNICODE_ESCAPE_START = "\\u";
    private const string UNICODE_ESCAPE_FORMAT = "x4";
    /* The control characters below space, which JSON needs escaped. */
    private const char LAST_CONTROL_CHARACTER = '\u001f';
    private const char ZERO_DIGIT = '0';
    private const char NEGATIVE_SIGN = '-';
    private const char EXPONENT_SYMBOL = 'E';
    private const char LOWER_EXPONENT_SYMBOL = 'e';
    private const char UNDERSCORE = '_';
    /* What an unquoted SNBT string may hold besides ASCII letters and digits. */
    private const string UNQUOTED_PUNCTUATION = "_-.+";
    /* What an identifier may hold besides lowercase ASCII letters and digits, as the game's
     * Identifier.isAllowedInIdentifier has it. */
    private const string IDENTIFIER_PUNCTUATION = "_:/.-";


    // Internal fields.
    internal ProviderTextFormat Format { get; private init; }
    internal IProviderNameResolver Names { get; private init; }


    // Private fields.
    private readonly StringBuilder _text = new();

    /* One entry for each object and list open, the innermost on top: whether it is a list, and whether anything
     * has been written in it yet, which decides whether the next thing needs a separator. */
    private readonly Stack<bool> _isOpenList = new();
    private readonly Stack<bool> _hasOpenContent = new();


    // Constructors.
    internal ProviderWriter(ProviderTextFormat format, IProviderNameResolver names)
    {
        Format = format;
        Names = names ?? throw new ArgumentNullException(nameof(names));
    }


    // Internal methods.
    internal void BeginObject()
    {
        BeginValue();
        _text.Append(ProviderSyntax.OBJECT_START);
        _isOpenList.Push(false);
        _hasOpenContent.Push(false);
    }

    /* An object whose first member is its type, as every provider and predicate is. */
    internal void BeginTypedObject(string type)
    {
        BeginObject();
        WriteKey(ProviderSyntax.KEY_TYPE);
        WriteText(type);
    }

    internal void EndObject()
    {
        Close(false);
        _text.Append(ProviderSyntax.OBJECT_END);
    }

    internal void BeginList()
    {
        BeginValue();
        _text.Append(ProviderSyntax.LIST_START);
        _isOpenList.Push(true);
        _hasOpenContent.Push(false);
    }

    internal void EndList()
    {
        Close(true);
        _text.Append(ProviderSyntax.LIST_END);
    }

    internal void WriteKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key, nameof(key));
        if ((_isOpenList.Count == 0) || _isOpenList.Peek())
        {
            throw new InvalidOperationException($"The key \"{key}\" is written outside an object.");
        }

        if (_hasOpenContent.Pop())
        {
            _text.Append(ProviderSyntax.SEPARATOR);
        }
        _hasOpenContent.Push(true);

        if (Format == ProviderTextFormat.Json)
        {
            AppendQuoted(key);
        }
        else
        {
            _text.Append(key);
        }
        _text.Append(ProviderSyntax.KEY_VALUE_SEPARATOR);
    }

    internal void WriteInt(int value)
    {
        BeginValue();
        _text.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    internal void WriteFloat(float value)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentException($"{value} has no SNBT or JSON form.", nameof(value));
        }

        BeginValue();
        _text.Append(GetPositionalText(value));
        if (Format == ProviderTextFormat.Snbt)
        {
            _text.Append(ProviderSyntax.FLOAT_SUFFIX);
        }
    }

    /* Text which SNBT may leave unquoted when it is one: a provider's type, or an objective. */
    internal void WriteText(string text)
    {
        ArgumentNullException.ThrowIfNull(text, nameof(text));
        BeginValue();
        if ((Format == ProviderTextFormat.Snbt) && IsUnquotedTextAllowed(text))
        {
            _text.Append(text);
            return;
        }
        AppendQuoted(text);
    }

    /* Text which is always quoted: a score holder, which may hold characters SNBT does not allow unquoted, such
     * as '#' or ':', or an identifier, whose ':' it never allows. */
    internal void WriteQuotedText(string text)
    {
        ArgumentNullException.ThrowIfNull(text, nameof(text));
        BeginValue();
        AppendQuoted(text);
    }

    /* An identifier written bare, which only a command's whole argument may be, where the command reads it as a
     * reference to a number provider file. Nothing else may be written with it, and it may hold only what the
     * game reads as part of an identifier, so that the command reads all of it and nothing more. */
    internal void WriteReference(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier, nameof(identifier));
        if ((_isOpenList.Count != 0) || (_text.Length != 0))
        {
            throw new InvalidOperationException(
                $"The reference \"{identifier}\" is written inside other text, which cannot read it bare.");
        }
        if ((identifier.Length == 0) || !identifier.All(IsIdentifierCharacter))
        {
            throw new ArgumentException(
                $"\"{identifier}\" holds what an identifier may not, so a command would not read it whole.",
                nameof(identifier));
        }
        _text.Append(identifier);
    }


    // Private methods.
    /* A value in a list is separated from the one before it, as a member of an object is by its key. */
    private void BeginValue()
    {
        if ((_isOpenList.Count == 0) || !_isOpenList.Peek())
        {
            return;
        }

        if (_hasOpenContent.Pop())
        {
            _text.Append(ProviderSyntax.SEPARATOR);
        }
        _hasOpenContent.Push(true);
    }

    private void Close(bool isList)
    {
        if ((_isOpenList.Count == 0) || (_isOpenList.Peek() != isList))
        {
            throw new InvalidOperationException($"No {(isList ? "list" : "object")} is open to close.");
        }
        _isOpenList.Pop();
        _hasOpenContent.Pop();
    }

    private void AppendQuoted(string text)
    {
        _text.Append(ProviderSyntax.QUOTE);
        foreach (char Character in text)
        {
            if ((Character == ProviderSyntax.QUOTE) || (Character == ProviderSyntax.ESCAPE))
            {
                _text.Append(ProviderSyntax.ESCAPE).Append(Character);
            }
            else if (Character <= LAST_CONTROL_CHARACTER)
            {
                /* JSON has an escape for these, and SNBT has none that every version reads. */
                if (Format != ProviderTextFormat.Json)
                {
                    throw new ArgumentException(
                        $"\"{text}\" holds a control character, which SNBT cannot quote.", nameof(text));
                }
                _text.Append(UNICODE_ESCAPE_START).Append(((int)Character).ToString(UNICODE_ESCAPE_FORMAT,
                    CultureInfo.InvariantCulture));
            }
            else
            {
                _text.Append(Character);
            }
        }
        _text.Append(ProviderSyntax.QUOTE);
    }

    /* Whether SNBT reads the text unquoted as this same string: it starts with a letter or '_', so it is not a
     * number, holds only the characters an unquoted string may, and is not a boolean. */
    private static bool IsUnquotedTextAllowed(string text)
    {
        if ((text.Length == 0) || (!char.IsAsciiLetter(text[0]) && (text[0] != UNDERSCORE)))
        {
            return false;
        }
        if (string.Equals(text, ProviderSyntax.TRUE_TEXT, StringComparison.OrdinalIgnoreCase)
            || string.Equals(text, ProviderSyntax.FALSE_TEXT, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return text.All(Character => char.IsAsciiLetterOrDigit(Character)
            || UNQUOTED_PUNCTUATION.Contains(Character));
    }

    private static bool IsIdentifierCharacter(char character) => char.IsAsciiDigit(character)
        || char.IsAsciiLetterLower(character) || IDENTIFIER_PUNCTUATION.Contains(character);

    /* The float's shortest round-trip digits, placed by their exponent: "1E+09" becomes "1000000000.0",
     * "1.5E-10" becomes "0.00000000015", and a whole number keeps a ".0" so that it stays a float. */
    private static string GetPositionalText(float value)
    {
        string Shortest = value.ToString(FLOAT_ROUND_TRIP_FORMAT, CultureInfo.InvariantCulture);
        bool IsNegative = Shortest[0] == NEGATIVE_SIGN;
        string Unsigned = IsNegative ? Shortest.Substring(1) : Shortest;

        string Significand = Unsigned;
        int Exponent = 0;
        int ExponentIndex = Unsigned.IndexOfAny(new[] { EXPONENT_SYMBOL, LOWER_EXPONENT_SYMBOL });
        if (ExponentIndex >= 0)
        {
            Significand = Unsigned.Substring(0, ExponentIndex);
            Exponent = int.Parse(Unsigned.Substring(ExponentIndex + 1), NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture);
        }

        int PointIndex = Significand.IndexOf(ProviderSyntax.DECIMAL_POINT);
        string IntegerDigits = (PointIndex >= 0) ? Significand.Substring(0, PointIndex) : Significand;
        string FractionDigits = (PointIndex >= 0) ? Significand.Substring(PointIndex + 1) : string.Empty;
        string Digits = IntegerDigits + FractionDigits;
        /* How many of the digits come before the point. */
        int PointPosition = IntegerDigits.Length + Exponent;

        StringBuilder Builder = new();
        if (IsNegative)
        {
            Builder.Append(NEGATIVE_SIGN);
        }
        if (PointPosition <= 0)
        {
            Builder.Append(ZERO_DIGIT).Append(ProviderSyntax.DECIMAL_POINT).Append(ZERO_DIGIT, -PointPosition)
                .Append(Digits);
        }
        else if (PointPosition >= Digits.Length)
        {
            Builder.Append(Digits).Append(ZERO_DIGIT, PointPosition - Digits.Length)
                .Append(ProviderSyntax.DECIMAL_POINT).Append(ZERO_DIGIT);
        }
        else
        {
            Builder.Append(Digits, 0, PointPosition).Append(ProviderSyntax.DECIMAL_POINT)
                .Append(Digits, PointPosition, Digits.Length - PointPosition);
        }
        return Builder.ToString();
    }


    // Inherited methods.
    public override string ToString() => _text.ToString();
}
