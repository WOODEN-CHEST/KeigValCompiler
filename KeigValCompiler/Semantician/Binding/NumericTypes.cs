using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* What the built-in numeric types are, as conversions and constants need to know them: the eight integer types,
 * char and decimal, and the range of values each integer type and char holds. */
internal static class NumericTypes
{
    // Internal static methods.
    /* One of the integer types, char or decimal, between which the library declares conversions. */
    internal static bool IsNumeric(SemanticType type)
    {
        ArgumentNullException.ThrowIfNull(type, nameof(type));

        LibraryType? Known = GetLibraryType(type);
        return (Known != null) && (LibraryTypes.Integers.Contains(Known) || (Known == LibraryTypes.Char)
            || (Known == LibraryTypes.Decimal));
    }

    /* One of the eight integer types, char not included. */
    internal static bool IsInteger(SemanticType type)
    {
        ArgumentNullException.ThrowIfNull(type, nameof(type));

        LibraryType? Known = GetLibraryType(type);
        return (Known != null) && LibraryTypes.Integers.Contains(Known);
    }

    internal static bool IsLibraryType(SemanticType type, LibraryType libraryType)
    {
        ArgumentNullException.ThrowIfNull(type, nameof(type));
        ArgumentNullException.ThrowIfNull(libraryType, nameof(libraryType));

        return GetLibraryType(type) == libraryType;
    }

    /* The smallest and the largest value an integer type or char holds, char holding what ushort does. */
    internal static (Int128 Minimum, Int128 Maximum) GetRange(LibraryType integerType)
    {
        ArgumentNullException.ThrowIfNull(integerType, nameof(integerType));

        LibraryType Stored = (integerType == LibraryTypes.Char) ? LibraryTypes.UInt16 : integerType;
        IntegerFacts Facts = IntegerFacts.Of(Stored) ?? throw new ArgumentException(
            $"\"{integerType}\" is neither an integer type nor char.", nameof(integerType));
        return (Facts.Minimum, Facts.Maximum);
    }

    /* Whether a value fits in an integer type or char. */
    internal static bool IsInRange(Int128 value, LibraryType integerType)
    {
        (Int128 Minimum, Int128 Maximum) = GetRange(integerType);
        return (value >= Minimum) && (value <= Maximum);
    }

    /* The type a built-in type is known as, or null for any other type. */
    internal static LibraryType? GetLibraryType(SemanticType type)
    {
        return (type as DeclaredType)?.LibraryType;
    }

    /* The decimal holding an integer exactly, which one does when the integer has at most nine significant
     * digits, its trailing zeros going into the exponent, as 1000000000000 does; false when it has more. An
     * integer constant converts implicitly to decimal only then (owner, 2026-11-27). Compiler side only. */
    internal static bool TryGetExactDecimal(Int128 value, out TwoIntDecimal dec)
    {
        Int128 Digits = Int128.Abs(value);
        int TrailingZeros = 0;
        while ((Digits != 0) && ((Digits % 10) == 0))
        {
            Digits /= 10;
            TrailingZeros++;
        }

        if (Digits > TwoIntDecimal.MAX_MANTISSA)
        {
            dec = TwoIntDecimal.Zero;
            return false;
        }
        int Mantissa = (int)Digits;
        dec = TwoIntDecimal.FromComponents((value < 0) ? -Mantissa : Mantissa,
            TrailingZeros + TwoIntDecimal.MANTISSA_EXPONENT);
        return true;
    }

    /* The decimal nearest to an integer, as the runtime converts one: rounded half away from zero to nine
     * significant digits, which the first digit dropped decides. Compiler side only. */
    internal static TwoIntDecimal ToDecimal(Int128 value)
    {
        if (TryGetExactDecimal(value, out TwoIntDecimal Exact))
        {
            return Exact;
        }

        Int128 Magnitude = Int128.Abs(value);
        int DroppedCount = 0;
        Int128 LastDropped = 0;
        while (Magnitude > TwoIntDecimal.MAX_MANTISSA)
        {
            LastDropped = Magnitude % 10;
            Magnitude /= 10;
            DroppedCount++;
        }
        if (LastDropped >= 5)
        {
            /* At most MANTISSA_LIMIT, which FromComponents takes back to nine digits. */
            Magnitude++;
        }
        int Mantissa = (int)Magnitude;
        return TwoIntDecimal.FromComponents((value < 0) ? -Mantissa : Mantissa,
            DroppedCount + TwoIntDecimal.MANTISSA_EXPONENT);
    }

    /* A decimal's integer part, truncated towards zero as the runtime's conversions to integers do; false for NaN,
     * the infinities, and an integer part past every integer type's range, which no conversion can keep. Compiler
     * side only. */
    internal static bool TryGetTruncatedInteger(TwoIntDecimal dec, out Int128 value)
    {
        value = 0;
        if (!TwoIntDecimal.IsFinite(dec))
        {
            return false;
        }

        TwoIntDecimal Whole = TwoIntDecimal.Truncate(dec);
        if (TwoIntDecimal.IsZero(Whole))
        {
            return true;
        }
        /* The value is the mantissa times ten to this; past 20, it is beyond ulong's range of about 1.8e19, and
         * Int128 still holds a mantissa so scaled. */
        int Scale = Whole.Exponent - TwoIntDecimal.MANTISSA_EXPONENT;
        if (Scale > 20)
        {
            return false;
        }

        Int128 Result = Whole.Mantissa;
        for (int Step = 0; Step < Scale; Step++)
        {
            Result *= 10;
        }
        for (int Step = Scale; Step < 0; Step++)
        {
            /* Exact: Truncate left no digits after the point. */
            Result /= 10;
        }
        value = Result;
        return true;
    }
}
