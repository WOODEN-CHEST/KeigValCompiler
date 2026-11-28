using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using KeigValCompiler.Datapack.DecimalRuntime;

namespace KeigValCompiler.Semantician;

/* A base-10 software floating point number built from two 32 bit signed integers.
 *
 *     value = Mantissa * 10^(Exponent - MANTISSA_EXPONENT)
 *
 * The mantissa holds nine significant decimal digits and carries the sign, so a finite non-zero
 * value always has a magnitude in [MIN_MANTISSA, MAX_MANTISSA]. Zero is the single representation
 * (0, 0); there is no negative zero.
 *
 * This type is a specification of the runtime's arithmetic rather than a convenience for the
 * compiler. Every operation a compiled program can reach runs a decimal program: an expression tree
 * of Java 26.3's number providers, which the datapack backend will write out as "compute" commands,
 * so that a constant the compiler works out is bit for bit what the datapack would compute. The
 * programs, and the rules all of them follow, are in Datapack/DecimalRuntime, and
 * TwoIntDecimalPrograms runs them.
 *
 * TryParse, Parse, ToString and the double, float and long conversions are compiler side: they turn
 * source literals into constants and constants back into text, which happens in the compiler and
 * never in a datapack. So are the classification and selection helpers, IsNaN, Abs, Min and the
 * rest, whose library counterparts are written in KGVL on top of the operators. They are marked as
 * such where they appear.
 *
 * Special values follow IEEE-754 in spirit: arithmetic never throws, overflow saturates to an
 * infinity, underflow flushes to zero, and every undefined operation produces NaN. Rounding is
 * round-half-away-from-zero rather than IEEE's round-half-to-even, because it costs one comparison
 * in commands instead of three. */
internal readonly struct TwoIntDecimal
{
    // Internal static fields.
    /* Mantissa shape. */
    internal const int MAX_MANTISSA = 999_999_999;
    internal const int MIN_MANTISSA = 100_000_000;
    internal const int MANTISSA_LIMIT = 1_000_000_000;
    internal const int MANTISSA_DIGIT_COUNT = 9;
    internal const int MANTISSA_EXPONENT = MANTISSA_DIGIT_COUNT - 1;

    /* Exponent range. The usable range is deliberately narrower than int so that every exponent
     * sum, difference and adjustment this type performs stays inside 32 bits without a check:
     * the widest of them is MAX_EXPONENT - MIN_EXPONENT, which is still below int.MaxValue. */
    internal const int MAX_EXPONENT = 999_999_999;
    internal const int MIN_EXPONENT = -MAX_EXPONENT;
    internal const int INFINITY_EXPONENT = int.MaxValue;

    /* Text. */
    internal const char DECIMAL_SEPARATOR_PERIOD = KGVL.DECIMAL_SEPARATOR;
    internal const char DECIMAL_SEPARATOR_COMMA = ',';
    internal const char NEGATION_SYMBOL = '-';
    internal const char POSITIVE_SYMBOL = '+';
    internal const char EXPONENT_SYMBOL = KGVL.DECIMAL_EXPONENT;
    internal const char DIGIT_SEPARATOR = KGVL.UNDERSCORE;
    internal const string NAN_TEXT = "NaN";
    internal const string POSITIVE_INFINITY_TEXT = "Infinity";
    internal const string NEGATIVE_INFINITY_TEXT = "-Infinity";

    /* Special values. */
    internal static TwoIntDecimal NaN { get; } = new(MANTISSA_LIMIT, 0);
    internal static TwoIntDecimal PositiveInfinity { get; } = new(MAX_MANTISSA, INFINITY_EXPONENT);
    internal static TwoIntDecimal NegativeInfinity { get; } = new(-MAX_MANTISSA, INFINITY_EXPONENT);
    internal static TwoIntDecimal MaxValue { get; } = new(MAX_MANTISSA, MAX_EXPONENT);
    internal static TwoIntDecimal MinValue { get; } = new(-MAX_MANTISSA, MAX_EXPONENT);
    internal static TwoIntDecimal Epsilon { get; } = new(MIN_MANTISSA, MIN_EXPONENT);

    /* Common values. */
    internal static TwoIntDecimal Zero { get; } = new(0, 0);
    internal static TwoIntDecimal One { get; } = new(MIN_MANTISSA, 0);
    internal static TwoIntDecimal Two { get; } = new(200_000_000, 0);
    internal static TwoIntDecimal Ten { get; } = new(MIN_MANTISSA, 1);
    internal static TwoIntDecimal Half { get; } = new(500_000_000, -1);

    /* Mathematical constants. */
    internal static TwoIntDecimal Pi { get; } = new(314_159_265, 0);
    internal static TwoIntDecimal Tau { get; } = new(628_318_531, 0);
    internal static TwoIntDecimal E { get; } = new(271_828_183, 0);


    // Private static fields.
    private static readonly int[] POWERS_OF_TEN = new int[]
    {
        1, 10, 100, 1_000, 10_000, 100_000, 1_000_000, 10_000_000, 100_000_000, 1_000_000_000
    };


    // Fields.
    internal int Mantissa { get; }
    internal int Exponent { get; }


    // Constructors.
    /* The raw constructor trusts its arguments and normalises nothing, so it is private. Everything
     * outside this type builds values through FromComponents, which normalises, or FromEncoding,
     * which checks. */
    private TwoIntDecimal(int mantissa, int exponent)
    {
        Mantissa = mantissa;
        Exponent = exponent;
    }

    internal TwoIntDecimal(int value)
    {
        TwoIntDecimal Converted = TwoIntDecimalPrograms.FromInt(value);
        Mantissa = Converted.Mantissa;
        Exponent = Converted.Exponent;
    }


    // Internal static methods.
    /* Construction. */
    /* Builds a value from a mantissa of any magnitude and an exponent, normalising the mantissa
     * back into [MIN_MANTISSA, MAX_MANTISSA] and saturating an exponent that leaves the usable
     * range to an infinity or to zero. This is the way to create a value from raw parts. */
    internal static TwoIntDecimal FromComponents(int mantissa, int exponent) =>
        TwoIntDecimalPrograms.Normalize(mantissa, exponent);

    /* A value from a mantissa and an exponent which already encode one, as every decimal program
     * leaves its result: a normalised finite value, zero as (0, 0), an infinity as
     * (+-MAX_MANTISSA, INFINITY_EXPONENT), or NaN as (MANTISSA_LIMIT, 0). Anything else means a
     * broken program, so it throws rather than normalising. */
    internal static TwoIntDecimal FromEncoding(int mantissa, int exponent)
    {
        int Magnitude = GetMagnitude(mantissa);
        bool IsZeroEncoding = (mantissa == 0) && (exponent == 0);
        bool IsFiniteEncoding = (Magnitude >= MIN_MANTISSA) && (Magnitude <= MAX_MANTISSA)
            && (exponent >= MIN_EXPONENT) && (exponent <= MAX_EXPONENT);
        bool IsInfinityEncoding = (Magnitude == MAX_MANTISSA) && (exponent == INFINITY_EXPONENT);
        bool IsNaNEncoding = (mantissa == NaN.Mantissa) && (exponent == NaN.Exponent);
        if (!IsZeroEncoding && !IsFiniteEncoding && !IsInfinityEncoding && !IsNaNEncoding)
        {
            throw new InvalidOperationException($"({mantissa}, {exponent}) does not encode a decimal.");
        }
        return new(mantissa, exponent);
    }

    /* Multiplies by a power of ten. The mantissa is untouched, so this is exact whenever the
     * result is representable at all; any int may be given, and one too far out saturates. */
    internal static TwoIntDecimal ScaleByPowerOfTen(TwoIntDecimal dec, int power) =>
        TwoIntDecimalPrograms.Scale(dec, power);

    /* Classification. Compiler side, as are the selection helpers below. */
    internal static bool IsNaN(TwoIntDecimal dec)
    {
        return (dec.Mantissa > MAX_MANTISSA) || (dec.Mantissa < -MAX_MANTISSA);
    }

    internal static bool IsInfinity(TwoIntDecimal dec)
    {
        return (dec.Exponent == INFINITY_EXPONENT) && !IsNaN(dec);
    }

    internal static bool IsPositiveInfinity(TwoIntDecimal dec) => IsInfinity(dec) && (dec.Mantissa > 0);

    internal static bool IsNegativeInfinity(TwoIntDecimal dec) => IsInfinity(dec) && (dec.Mantissa < 0);

    internal static bool IsFinite(TwoIntDecimal dec) => !IsNaN(dec) && !IsInfinity(dec);

    internal static bool IsZero(TwoIntDecimal dec) => dec.Mantissa == 0;

    internal static bool IsInteger(TwoIntDecimal dec)
    {
        if (!IsFinite(dec))
        {
            return false;
        }
        return GetFractionDigits(dec) == 0;
    }

    /* Whether the value is an integer whose units digit is odd. An integer with digits past the mantissa's
     * is a whole number of tens, so even; any other has its units digit as the mantissa's last integer
     * digit, so no division of the value is needed to tell. */
    internal static bool IsOddInteger(TwoIntDecimal dec)
    {
        if (!IsInteger(dec) || (dec.Exponent > MANTISSA_EXPONENT))
        {
            return false;
        }

        int IntegerDigits = GetMagnitude(dec.Mantissa) / POWERS_OF_TEN[MANTISSA_EXPONENT - dec.Exponent];
        return (IntegerDigits % 2) == 1;
    }

    internal static int Sign(TwoIntDecimal dec)
    {
        if (dec.Mantissa < 0)
        {
            return -1;
        }
        if (dec.Mantissa > 0)
        {
            return 1;
        }
        return 0;
    }

    /* Selection. */
    internal static TwoIntDecimal Abs(TwoIntDecimal dec)
    {
        if (IsNaN(dec) || (dec.Mantissa >= 0))
        {
            return dec;
        }
        return new(-dec.Mantissa, dec.Exponent);
    }

    internal static TwoIntDecimal Min(TwoIntDecimal a, TwoIntDecimal b)
    {
        if (IsNaN(a) || IsNaN(b))
        {
            return NaN;
        }
        return Compare(a, b) <= 0 ? a : b;
    }

    internal static TwoIntDecimal Max(TwoIntDecimal a, TwoIntDecimal b)
    {
        if (IsNaN(a) || IsNaN(b))
        {
            return NaN;
        }
        return Compare(a, b) >= 0 ? a : b;
    }

    internal static TwoIntDecimal Clamp(TwoIntDecimal dec, TwoIntDecimal min, TwoIntDecimal max)
    {
        return Min(Max(dec, min), max);
    }

    /* Rounding. */
    internal static TwoIntDecimal Truncate(TwoIntDecimal dec) =>
        TwoIntDecimalPrograms.Round(dec, DecimalRoundingMode.TowardsZero);

    internal static TwoIntDecimal Floor(TwoIntDecimal dec) =>
        TwoIntDecimalPrograms.Round(dec, DecimalRoundingMode.Down);

    internal static TwoIntDecimal Ceil(TwoIntDecimal dec) =>
        TwoIntDecimalPrograms.Round(dec, DecimalRoundingMode.Up);

    internal static TwoIntDecimal Round(TwoIntDecimal dec) =>
        TwoIntDecimalPrograms.Round(dec, DecimalRoundingMode.HalfAwayFromZero);

    /* Rounds to a number of digits after the decimal point, or for a negative number to tens,
     * hundreds and so on, halves away from zero. It rounds where the moved point falls, so it
     * saturates only when the rounded value cannot be held. */
    internal static TwoIntDecimal Round(TwoIntDecimal dec, int decimalPlaces) =>
        TwoIntDecimalPrograms.RoundToDecimals(dec, decimalPlaces);

    /* Ordering. Returns -1, 0 or 1 and must not be handed a NaN, which has no place in an order. */
    internal static int Compare(TwoIntDecimal a, TwoIntDecimal b) => TwoIntDecimalPrograms.Compare(a, b);

    /* Text. This is the one parser for decimal text, and that includes the literals in KGVL source:
     * the source parser only finds where a literal starts and ends and hands its text over, so what
     * counts as a valid decimal is decided here and nowhere else. */
    internal static bool TryParse(string number, out TwoIntDecimal dec)
    {
        return TryParse(number, DecimalParseOptions.None, out dec, out _);
    }

    /* Reports what was wrong and where instead of throwing, so that the compiler can queue a
     * malformed literal as an error and carry on parsing. A number too large or too close to zero to
     * be held is an error rather than an infinity or a zero, since text that says a number meant
     * that number. */
    internal static bool TryParse(string number, DecimalParseOptions options, out TwoIntDecimal dec,
        out DecimalParseError error)
    {
        dec = Zero;
        error = default;

        if (string.IsNullOrWhiteSpace(number))
        {
            error = new(DecimalParseErrorKind.Empty, 0);
            return false;
        }

        /* Trimmed by index rather than with Trim, so that an error index still points into the text
         * the caller holds. */
        int StartIndex = 0;
        int EndIndex = number.Length;
        while (char.IsWhiteSpace(number[StartIndex]))
        {
            StartIndex++;
        }
        while (char.IsWhiteSpace(number[EndIndex - 1]))
        {
            EndIndex--;
        }

        string Text = number.Substring(StartIndex, EndIndex - StartIndex);
        if (string.Equals(Text, NAN_TEXT, StringComparison.OrdinalIgnoreCase))
        {
            dec = NaN;
            return true;
        }
        if (string.Equals(Text, POSITIVE_INFINITY_TEXT, StringComparison.OrdinalIgnoreCase))
        {
            dec = PositiveInfinity;
            return true;
        }
        if (string.Equals(Text, NEGATIVE_INFINITY_TEXT, StringComparison.OrdinalIgnoreCase))
        {
            dec = NegativeInfinity;
            return true;
        }

        return TryParseNumber(number, StartIndex, EndIndex, options, out dec, out error);
    }

    /* A number out of range is an overflow, as for any other numeric conversion; anything else wrong
     * with the text is a format error. */
    internal static TwoIntDecimal Parse(string number)
    {
        ArgumentNullException.ThrowIfNull(number, nameof(number));

        if (TryParse(number, DecimalParseOptions.None, out TwoIntDecimal Result, out DecimalParseError Error))
        {
            return Result;
        }

        string Message = $"\"{number}\" could not be parsed as a decimal number: {Error}.";
        if ((Error.Kind == DecimalParseErrorKind.Overflow) || (Error.Kind == DecimalParseErrorKind.Underflow))
        {
            throw new OverflowException(Message);
        }
        throw new FormatException(Message);
    }


    // Private static methods.
    /* Primitives. */
    /* The magnitude of a mantissa. int.MinValue has no positive counterpart, so it saturates; it is
     * outside the mantissa range and therefore already a NaN encoding by the time it gets here. */
    private static int GetMagnitude(int value)
    {
        if (value == int.MinValue)
        {
            return int.MaxValue;
        }
        return value < 0 ? -value : value;
    }

    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
        {
            return min;
        }
        if (value > max)
        {
            return max;
        }
        return value;
    }

    /* Rounding helpers. */
    /* The number of mantissa digits that sit after the decimal point. */
    private static int GetFractionDigitCount(TwoIntDecimal dec)
    {
        return Clamp(MANTISSA_EXPONENT - dec.Exponent, 0, MANTISSA_DIGIT_COUNT);
    }

    /* The mantissa digits after the decimal point, as a non-negative number. */
    private static int GetFractionDigits(TwoIntDecimal dec)
    {
        return GetMagnitude(dec.Mantissa) % POWERS_OF_TEN[GetFractionDigitCount(dec)];
    }

    /* Conversion. Compiler side. */
    /* KGVL's 64 bit integers do not exist on the target yet -- they will have to be synthesised
     * from pairs of scoreboard values just as this type is -- so the two long conversions run on
     * the host only, and the backend will need its own lowering once that type exists. */
    private static TwoIntDecimal FromInt64(long value)
    {
        if (value == 0L)
        {
            return Zero;
        }

        int Sign = value < 0L ? -1 : 1;
        ulong Magnitude = value < 0L ? ((ulong)(-(value + 1L)) + 1UL) : (ulong)value;
        int Exponent = 0;

        ulong DroppedDigit = 0UL;
        while (Magnitude > MAX_MANTISSA)
        {
            DroppedDigit = Magnitude % 10UL;
            Magnitude /= 10UL;
            Exponent++;
        }
        if (DroppedDigit >= 5UL)
        {
            Magnitude++;
        }
        while (Magnitude < MIN_MANTISSA)
        {
            Magnitude *= 10UL;
            Exponent--;
        }

        return FromComponents(Sign * (int)Magnitude, Exponent + MANTISSA_EXPONENT);
    }

    private static long ToInt64(TwoIntDecimal dec)
    {
        if (!IsFinite(dec) || (dec.Mantissa == 0))
        {
            return 0L;
        }

        TwoIntDecimal Truncated = Truncate(dec);
        if (Truncated.Mantissa == 0)
        {
            return 0L;
        }
        if (Truncated.Exponent > 18)
        {
            return Truncated.Mantissa < 0 ? long.MinValue : long.MaxValue;
        }

        int Sign = Truncated.Mantissa < 0 ? -1 : 1;
        long Magnitude = GetMagnitude(Truncated.Mantissa);
        int Shift = Truncated.Exponent - MANTISSA_EXPONENT;

        if (Shift < 0)
        {
            Magnitude /= POWERS_OF_TEN[-Shift];
        }
        else
        {
            for (int i = 0; i < Shift; i++)
            {
                if (Magnitude > (long.MaxValue / 10L))
                {
                    return Sign < 0 ? long.MinValue : long.MaxValue;
                }
                Magnitude *= 10L;
            }
        }
        return Sign * Magnitude;
    }

    /* Text helpers. Compiler side only. */
    /* Parses the characters from startIndex up to endIndex. Error indices are into the whole text. */
    private static bool TryParseNumber(string text, int startIndex, int endIndex, DecimalParseOptions options,
        out TwoIntDecimal dec, out DecimalParseError error)
    {
        dec = Zero;
        error = default;

        int Index = startIndex;
        bool IsNegative = false;
        if ((text[Index] == NEGATION_SYMBOL) || (text[Index] == POSITIVE_SYMBOL))
        {
            IsNegative = text[Index] == NEGATION_SYMBOL;
            Index++;
        }

        int Mantissa = 0;
        int TakenDigitCount = 0;
        int RoundDigit = 0;
        int DigitStreamIndex = 0;
        int IntegerDigitCount = 0;
        int FirstSignificantIndex = 0;
        bool HasFoundSignificantDigit = false;
        bool HasSeparator = false;
        bool HasAnyDigit = false;

        while ((Index < endIndex) && !IsExponentSymbol(text[Index]))
        {
            char Character = text[Index];

            if (char.IsAsciiDigit(Character))
            {
                int Digit = Character - '0';
                HasAnyDigit = true;

                if (!HasSeparator)
                {
                    IntegerDigitCount++;
                }
                if (!HasFoundSignificantDigit && (Digit != 0))
                {
                    HasFoundSignificantDigit = true;
                    FirstSignificantIndex = DigitStreamIndex;
                }
                if (HasFoundSignificantDigit)
                {
                    if (TakenDigitCount < MANTISSA_DIGIT_COUNT)
                    {
                        Mantissa = (Mantissa * 10) + Digit;
                        TakenDigitCount++;
                    }
                    else if (TakenDigitCount == MANTISSA_DIGIT_COUNT)
                    {
                        RoundDigit = Digit;
                        TakenDigitCount++;
                    }
                }
                DigitStreamIndex++;
            }
            else if ((Character == DECIMAL_SEPARATOR_PERIOD) || (Character == DECIMAL_SEPARATOR_COMMA))
            {
                if (HasSeparator)
                {
                    error = new(DecimalParseErrorKind.MultipleSeparators, Index);
                    return false;
                }
                HasSeparator = true;
            }
            else if (IsDigitSeparator(Character, options))
            {
                /* Stands for nothing, so it is only checked for where it stands. */
                if (!IsBetweenDigits(text, Index, startIndex, endIndex))
                {
                    error = new(DecimalParseErrorKind.MisplacedDigitSeparator, Index);
                    return false;
                }
            }
            else
            {
                error = new(DecimalParseErrorKind.UnexpectedCharacter, Index);
                return false;
            }
            Index++;
        }

        if (!HasAnyDigit)
        {
            error = new(DecimalParseErrorKind.MissingDigits, Index);
            return false;
        }

        /* The loop stopped either at the end or on the exponent symbol, which is skipped. */
        long WrittenExponent = 0L;
        if ((Index < endIndex)
            && !TryParseExponent(text, Index + 1, endIndex, options, out WrittenExponent, out error))
        {
            return false;
        }

        if (!HasFoundSignificantDigit)
        {
            dec = Zero;
            return true;
        }

        while (TakenDigitCount < MANTISSA_DIGIT_COUNT)
        {
            Mantissa *= 10;
            TakenDigitCount++;
        }

        /* The digit stream index of the first significant digit measures how far that digit sits
         * from the last digit before the decimal point. */
        long Exponent = (IntegerDigitCount - 1L) - FirstSignificantIndex + WrittenExponent;
        if (RoundDigit >= 5)
        {
            Mantissa++;
            if (Mantissa > MAX_MANTISSA)
            {
                /* Nine nines rounded up is exactly MANTISSA_LIMIT, one digit too long. */
                Mantissa /= 10;
                Exponent++;
            }
        }

        /* Checked after rounding, because rounding up can carry a number that was just in range out
         * of it. */
        if (Exponent > MAX_EXPONENT)
        {
            error = new(DecimalParseErrorKind.Overflow, startIndex);
            return false;
        }
        if (Exponent < MIN_EXPONENT)
        {
            error = new(DecimalParseErrorKind.Underflow, startIndex);
            return false;
        }

        dec = FromComponents(IsNegative ? -Mantissa : Mantissa, (int)Exponent);
        return true;
    }

    /* Parses the exponent's sign and digits, from just after the exponent symbol up to endIndex. */
    private static bool TryParseExponent(string text, int startIndex, int endIndex,
        DecimalParseOptions options, out long exponent, out DecimalParseError error)
    {
        exponent = 0L;
        error = default;

        int Index = startIndex;
        bool IsNegative = false;
        if ((Index < endIndex) && ((text[Index] == NEGATION_SYMBOL) || (text[Index] == POSITIVE_SYMBOL)))
        {
            IsNegative = text[Index] == NEGATION_SYMBOL;
            Index++;
        }
        /* A separator here is still reported as a separator, just a misplaced one, by the loop. */
        if ((Index >= endIndex)
            || (!char.IsAsciiDigit(text[Index]) && !IsDigitSeparator(text[Index], options)))
        {
            error = new(DecimalParseErrorKind.MissingExponentDigits, Index);
            return false;
        }

        long Value = 0L;
        while (Index < endIndex)
        {
            if (IsDigitSeparator(text[Index], options))
            {
                if (!IsBetweenDigits(text, Index, startIndex, endIndex))
                {
                    error = new(DecimalParseErrorKind.MisplacedDigitSeparator, Index);
                    return false;
                }
                Index++;
                continue;
            }
            if (!char.IsAsciiDigit(text[Index]))
            {
                error = new(DecimalParseErrorKind.UnexpectedCharacter, Index);
                return false;
            }
            /* Anything past the usable exponent range is an error anyway, so it stops accumulating. */
            if (Value <= MAX_EXPONENT)
            {
                Value = (Value * 10L) + (text[Index] - '0');
            }
            Index++;
        }

        exponent = IsNegative ? -Value : Value;
        return true;
    }

    private static bool IsExponentSymbol(char character)
    {
        return char.ToLowerInvariant(character) == EXPONENT_SYMBOL;
    }

    private static bool IsDigitSeparator(char character, DecimalParseOptions options)
    {
        return (character == DIGIT_SEPARATOR) && ((options & DecimalParseOptions.AllowDigitSeparators) > 0);
    }

    /* Whether the digit separator at the index has a digit on both sides once any neighbouring
     * separators are skipped. A point, an exponent symbol and a sign are not digits, so a separator
     * can never reach across from one part of a number into another. */
    private static bool IsBetweenDigits(string text, int index, int startIndex, int endIndex)
    {
        int Before = index - 1;
        while ((Before >= startIndex) && (text[Before] == DIGIT_SEPARATOR))
        {
            Before--;
        }
        int After = index + 1;
        while ((After < endIndex) && (text[After] == DIGIT_SEPARATOR))
        {
            After++;
        }

        return (Before >= startIndex) && char.IsAsciiDigit(text[Before])
            && (After < endIndex) && char.IsAsciiDigit(text[After]);
    }

    private static string TrimTrailingZeros(string digits)
    {
        int Length = digits.Length;
        while ((Length > 0) && (digits[Length - 1] == '0'))
        {
            Length--;
        }
        return digits.Substring(0, Length);
    }

    private static string GetScientificNotationString(TwoIntDecimal dec, string digits)
    {
        StringBuilder Builder = new();

        if (dec.Mantissa < 0)
        {
            Builder.Append(NEGATION_SYMBOL);
        }
        Builder.Append(digits[0]);

        string Fraction = TrimTrailingZeros(digits.Substring(1));
        if (Fraction.Length > 0)
        {
            Builder.Append(DECIMAL_SEPARATOR_PERIOD);
            Builder.Append(Fraction);
        }

        Builder.Append(EXPONENT_SYMBOL);
        Builder.Append(dec.Exponent.ToString(CultureInfo.InvariantCulture));
        return Builder.ToString();
    }

    private static string GetRegularString(TwoIntDecimal dec, string digits)
    {
        StringBuilder Builder = new();

        if (dec.Mantissa < 0)
        {
            Builder.Append(NEGATION_SYMBOL);
        }

        if (dec.Exponent < 0)
        {
            Builder.Append('0');
            Builder.Append(DECIMAL_SEPARATOR_PERIOD);
            for (int i = dec.Exponent + 1; i < 0; i++)
            {
                Builder.Append('0');
            }
            Builder.Append(TrimTrailingZeros(digits));
            return Builder.ToString();
        }

        if (dec.Exponent >= MANTISSA_EXPONENT)
        {
            Builder.Append(digits);
            for (int i = MANTISSA_EXPONENT; i < dec.Exponent; i++)
            {
                Builder.Append('0');
            }
            return Builder.ToString();
        }

        Builder.Append(digits.Substring(0, dec.Exponent + 1));
        string Fraction = TrimTrailingZeros(digits.Substring(dec.Exponent + 1));
        if (Fraction.Length > 0)
        {
            Builder.Append(DECIMAL_SEPARATOR_PERIOD);
            Builder.Append(Fraction);
        }
        return Builder.ToString();
    }


    // Inherited methods.
    public override string ToString()
    {
        if (IsNaN(this))
        {
            return NAN_TEXT;
        }
        if (IsInfinity(this))
        {
            return Mantissa < 0 ? NEGATIVE_INFINITY_TEXT : POSITIVE_INFINITY_TEXT;
        }
        if (Mantissa == 0)
        {
            return "0";
        }

        string Digits = GetMagnitude(Mantissa).ToString("D9", CultureInfo.InvariantCulture);

        const int SCIENTIFIC_NOTATION_MAX_EXPONENT = 17;
        const int SCIENTIFIC_NOTATION_MIN_EXPONENT = -9;
        if ((Exponent > SCIENTIFIC_NOTATION_MAX_EXPONENT) || (Exponent < SCIENTIFIC_NOTATION_MIN_EXPONENT))
        {
            return GetScientificNotationString(this, Digits);
        }
        return GetRegularString(this, Digits);
    }

    public override bool Equals([NotNullWhen(true)] object? obj)
    {
        if (obj is TwoIntDecimal Other)
        {
            /* Unlike the == operator this is reflexive even for NaN, because a value has to be able
             * to find itself again in a dictionary. */
            return (Mantissa == Other.Mantissa) && (Exponent == Other.Exponent);
        }
        return false;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Mantissa, Exponent);
    }


    // Operators.
    public static bool operator ==(TwoIntDecimal a, TwoIntDecimal b) => TwoIntDecimalPrograms.AreEqual(a, b);

    public static bool operator !=(TwoIntDecimal a, TwoIntDecimal b) => !(a == b);

    public static bool operator >(TwoIntDecimal a, TwoIntDecimal b) =>
        TwoIntDecimalPrograms.IsGreaterThan(a, b);

    public static bool operator <(TwoIntDecimal a, TwoIntDecimal b) => TwoIntDecimalPrograms.IsLessThan(a, b);

    public static bool operator >=(TwoIntDecimal a, TwoIntDecimal b) =>
        TwoIntDecimalPrograms.IsGreaterThanOrEqual(a, b);

    public static bool operator <=(TwoIntDecimal a, TwoIntDecimal b) =>
        TwoIntDecimalPrograms.IsLessThanOrEqual(a, b);

    public static TwoIntDecimal operator +(TwoIntDecimal a) => a;

    public static TwoIntDecimal operator -(TwoIntDecimal a) => TwoIntDecimalPrograms.Negate(a);

    public static TwoIntDecimal operator +(TwoIntDecimal a, TwoIntDecimal b) => TwoIntDecimalPrograms.Add(a, b);

    public static TwoIntDecimal operator -(TwoIntDecimal a, TwoIntDecimal b) =>
        TwoIntDecimalPrograms.Subtract(a, b);

    public static TwoIntDecimal operator *(TwoIntDecimal a, TwoIntDecimal b) =>
        TwoIntDecimalPrograms.Multiply(a, b);

    public static TwoIntDecimal operator /(TwoIntDecimal a, TwoIntDecimal b) =>
        TwoIntDecimalPrograms.Divide(a, b);

    /* The truncated remainder, a - b * Truncate(a / b), which takes the sign of a, as C#'s does, and
     * is exact. */
    public static TwoIntDecimal operator %(TwoIntDecimal a, TwoIntDecimal b) =>
        TwoIntDecimalPrograms.Remainder(a, b);

    public static TwoIntDecimal operator ++(TwoIntDecimal dec) => TwoIntDecimalPrograms.Add(dec, One);

    public static TwoIntDecimal operator --(TwoIntDecimal dec) => TwoIntDecimalPrograms.Subtract(dec, One);

    public static implicit operator TwoIntDecimal(byte number) => TwoIntDecimalPrograms.FromInt(number);

    public static implicit operator TwoIntDecimal(short number) => TwoIntDecimalPrograms.FromInt(number);

    public static implicit operator TwoIntDecimal(int number) => TwoIntDecimalPrograms.FromInt(number);

    /* Truncates towards zero, saturating at the int range, with NaN and the infinities giving 0. */
    public static explicit operator int(TwoIntDecimal dec) => TwoIntDecimalPrograms.ToInt(dec);

    public static explicit operator short(TwoIntDecimal dec) => (short)TwoIntDecimalPrograms.ToInt(dec);

    public static explicit operator byte(TwoIntDecimal dec) => (byte)TwoIntDecimalPrograms.ToInt(dec);

    /* Host side conversions. These exist so that the compiler and its tests can move values in and
     * out of the type; a datapack has no double and the backend must never emit them. Both go
     * through the decimal text form rather than through binary floating point arithmetic, so no
     * base-2 rounding is introduced on the way. */
    public static explicit operator TwoIntDecimal(double number)
    {
        if (double.IsNaN(number))
        {
            return NaN;
        }
        if (double.IsPositiveInfinity(number))
        {
            return PositiveInfinity;
        }
        if (double.IsNegativeInfinity(number))
        {
            return NegativeInfinity;
        }

        /* The round-trip text of a finite double is always a valid decimal, so this never throws. */
        return Parse(number.ToString("R", CultureInfo.InvariantCulture));
    }

    public static explicit operator double(TwoIntDecimal dec)
    {
        if (IsNaN(dec))
        {
            return double.NaN;
        }
        if (IsInfinity(dec))
        {
            return dec.Mantissa < 0 ? double.NegativeInfinity : double.PositiveInfinity;
        }
        if (dec.Mantissa == 0)
        {
            return 0d;
        }

        string Digits = GetMagnitude(dec.Mantissa).ToString("D9", CultureInfo.InvariantCulture);
        return double.Parse(GetScientificNotationString(dec, Digits), NumberStyles.Float,
            CultureInfo.InvariantCulture);
    }

    public static implicit operator TwoIntDecimal(long number) => FromInt64(number);

    public static explicit operator long(TwoIntDecimal dec) => ToInt64(dec);

    public static explicit operator float(TwoIntDecimal dec) => (float)(double)dec;
}
