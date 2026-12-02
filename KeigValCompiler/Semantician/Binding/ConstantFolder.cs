using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* Works out constants as C# does, and as the runtime would compute them, decimals with TwoIntDecimal. Integer
 * constants are checked, as in C#, unless they are written inside "unchecked", where they wrap around. */
internal static class ConstantFolder
{
    // Internal static methods.
    /* A constant converted implicitly, which is still a constant when C# says so: through the identity, a numeric
     * conversion, a constant's own conversion to a smaller integer type or a zero to an enum, the literal null to
     * a reference type or a Nullable, which Roslyn keeps a constant too, and a reference conversion of a constant
     * which is null. Null when the result is no constant. An implicit numeric conversion never loses
     * the value, so it is only given its new type, or for a decimal, the decimal it is. */
    internal static ConstantValue? FoldImplicitConversion(ConstantValue? value, Conversion conversion,
        SemanticType target)
    {
        ArgumentNullException.ThrowIfNull(conversion, nameof(conversion));
        ArgumentNullException.ThrowIfNull(target, nameof(target));

        if (value == null)
        {
            return null;
        }
        switch (conversion.Kind)
        {
            case ConversionKind.Identity:
                return value;

            case ConversionKind.ImplicitConstant:
                /* An integer constant converted to decimal is the decimal holding it exactly. */
                if (NumericTypes.IsLibraryType(target, LibraryTypes.Decimal)
                    && NumericTypes.TryGetExactDecimal(value.Integer, out TwoIntDecimal Exact))
                {
                    return ConstantValue.FromDecimal(Exact);
                }
                return ConstantValue.FromInteger(value.Integer);

            case ConversionKind.ImplicitEnumeration:
                return ConstantValue.FromInteger(value.Integer);

            case ConversionKind.ImplicitNumeric:
                return FoldWideningNumeric(value, target);

            case ConversionKind.NullLiteral:
                return ConstantValue.Null;

            case ConversionKind.ImplicitReference:
                return (value.Kind == ConstantValueKind.Null) ? value : null;

            default:
                return null;
        }
    }

    /* A constant converted explicitly, which is still a constant when C# says so. Between the numeric types, and
     * between them and enums, whose values are ints, the value is converted as the runtime converts it: an integer
     * or a char kept as it is, a decimal truncated towards zero, and an integer made a decimal rounded to its nine
     * digits. A value which does not fit its target is no constant, and isOutOfRange says so, for the caller to
     * report, since as in C#, a constant out of its target's range is an error, casts included, but for an integer
     * or a char converted in an explicitly unchecked context, which wraps around to fit, keeping its low bits. A
     * decimal's conversions to integers are checked in every context. Null stays a constant through an explicit
     * reference conversion, as in C#; every other conversion keeps a constant only where an implicit one would. */
    internal static ConstantValue? FoldExplicitConversion(ConstantValue? value, Conversion conversion,
        SemanticType target, OverflowContext context, out bool isOutOfRange)
    {
        ArgumentNullException.ThrowIfNull(conversion, nameof(conversion));
        ArgumentNullException.ThrowIfNull(target, nameof(target));

        isOutOfRange = false;
        if (value == null)
        {
            return null;
        }
        if (conversion.Kind == ConversionKind.ExplicitReference)
        {
            return (value.Kind == ConstantValueKind.Null) ? value : null;
        }
        if ((conversion.Kind != ConversionKind.ExplicitNumeric)
            && (conversion.Kind != ConversionKind.ExplicitEnumeration))
        {
            return FoldImplicitConversion(value, conversion, target);
        }

        bool IsTargetEnum = target is DeclaredType { Declaration: PackEnumeration };
        LibraryType? Target = IsTargetEnum ? LibraryTypes.Int32 : NumericTypes.GetLibraryType(target);
        if (Target == LibraryTypes.Decimal)
        {
            return (value.Kind == ConstantValueKind.Decimal) ? value
                : ConstantValue.FromDecimal(NumericTypes.ToDecimal(value.Integer));
        }

        Int128 Whole = value.Integer;
        if ((value.Kind == ConstantValueKind.Decimal)
            && !NumericTypes.TryGetTruncatedInteger(value.Decimal, out Whole))
        {
            isOutOfRange = true;
            return null;
        }
        if (Target == null)
        {
            return null;
        }
        if (!NumericTypes.IsInRange(Whole, Target))
        {
            if ((context != OverflowContext.ExplicitlyUnchecked) || (value.Kind == ConstantValueKind.Decimal))
            {
                isOutOfRange = true;
                return null;
            }
            Whole = WrapTo(Whole, Target);
        }
        return (Target == LibraryTypes.Char) ? ConstantValue.FromChar((char)Whole) : ConstantValue.FromInteger(Whole);
    }

    /* An operator on constants, worked out as C# works it out, when C# says it gives a constant: one of the
     * library's builtin operators, its string concatenation and inequality (WellKnownMember), or one the language
     * gives enums, never a lifted one, on constant operands already converted to what it takes; FoldNullableEquality
     * is Roslyn's one exception. An integer result outside its type is an error, as in C#, and gives no constant,
     * but in an explicitly unchecked context, where it wraps around, keeping its low bits; an integer divided by zero
     * is an error in every context. Decimals are worked out as the runtime works them out, with no error. */
    internal static ConstantValue? FoldOperator(OperatorCandidate candidate, IReadOnlyList<ConstantValue?> operands,
        OverflowContext context, out ConstantFoldError error)
    {
        ArgumentNullException.ThrowIfNull(candidate, nameof(candidate));
        ArgumentNullException.ThrowIfNull(operands, nameof(operands));

        error = ConstantFoldError.None;
        if (candidate.IsLifted || operands.Any(operand => operand == null))
        {
            return null;
        }

        ConstantValue First = operands[0]!;
        ConstantValue? Second = (operands.Count > 1) ? operands[1] : null;
        bool IsWrapping = context == OverflowContext.ExplicitlyUnchecked;
        if (candidate.Source == OperatorSource.Enumeration)
        {
            return FoldEnumeration(candidate.Operator, First.Integer, Second?.Integer, IsWrapping, out error);
        }
        if ((candidate.Source == OperatorSource.Declared) && (candidate.Method?.WellKnown is WellKnownMember Known)
            && (Second != null))
        {
            return FoldWellKnownString(Known, First.Text, Second.Text);
        }
        if ((candidate.Source != OperatorSource.Declared)
            || (candidate.Method?.Intrinsic is not IntrinsicOperation Operation))
        {
            return null;
        }

        return First.Kind switch
        {
            ConstantValueKind.Decimal => FoldDecimal(Operation, First.Decimal, Second?.Decimal),
            ConstantValueKind.Boolean => FoldBoolean(Operation, First.Boolean, Second?.Boolean ?? false),
            ConstantValueKind.Integer => FoldInteger(Operation, candidate.ParameterTypes[0], candidate.ReturnType,
                First.Integer, Second?.Integer ?? 0, IsWrapping, out error),
            ConstantValueKind.String or ConstantValueKind.Null when Second != null => FoldStringEquality(Operation,
                First.Text, Second.Text),
            _ => null
        };
    }

    /* A lifted "==" or "!=", user-defined ones included, between two values each converted from a constant, at
     * least one of them null, which Roslyn makes a constant after the native compiler, against C#'s specification:
     * whether both are null, for "==", or not, for "!=". As in Roslyn, a predefined operator comparing the literal
     * null with a value written as a Nullable, as "(int?)5 == null", is no constant, Roslyn comparing them in another
     * way; "5 == null" is one. Null for anything else. */
    internal static ConstantValue? FoldNullableEquality(OperatorCandidate candidate, BoundExpression left,
        BoundExpression right)
    {
        ArgumentNullException.ThrowIfNull(candidate, nameof(candidate));
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));

        if (!candidate.IsLifted
            || (candidate.Operator is not (OverloadableOperator.Equals or OverloadableOperator.NotEquals))
            || (left is not BoundConversion Left) || (right is not BoundConversion Right)
            || (Left.Operand.ConstantValue is not ConstantValue First)
            || (Right.Operand.ConstantValue is not ConstantValue Second))
        {
            return null;
        }

        bool IsFirstNull = First.Kind == ConstantValueKind.Null;
        bool IsSecondNull = Second.Kind == ConstantValueKind.Null;
        if (!IsFirstNull && !IsSecondNull)
        {
            return null;
        }
        bool IsPredefined = (candidate.Source != OperatorSource.Declared) || (candidate.Method?.Intrinsic != null);
        if (IsPredefined && ((IsConvertedNullLiteral(Left) && IsWrittenNullable(Right))
            || (IsConvertedNullLiteral(Right) && IsWrittenNullable(Left))))
        {
            return null;
        }
        return ConstantValue.FromBoolean((IsFirstNull == IsSecondNull)
            == (candidate.Operator == OverloadableOperator.Equals));
    }


    // Private static methods.
    /* The literal null converted where a value of a type was needed, and not by a cast. */
    private static bool IsConvertedNullLiteral(BoundConversion conversion)
    {
        return !conversion.IsExplicitlyWritten && ExpressionBinder.IsNullLiteral(conversion.Operand);
    }

    /* Whether a value converted for an operator is of a Nullable type as written: its cast's type when it is a
     * cast, and otherwise the type of what was converted. */
    private static bool IsWrittenNullable(BoundConversion conversion)
    {
        SemanticType? Written = conversion.IsExplicitlyWritten ? conversion.Type : conversion.Operand.Type;
        return (Written != null) && NumericTypes.IsLibraryType(Written, LibraryTypes.Nullable);
    }

    /* An operation of the library's on integers, of the operand type given, giving the result type given, worked
     * out exactly and then checked to fit, or wrapped around to fit when isWrapping, or, for bits and shifts, kept
     * to the type's width, as C# keeps them: a shift's count masked to the width, and an unsigned shift of a signed
     * value shifting its bits. */
    private static ConstantValue? FoldInteger(IntrinsicOperation operation, SemanticType operandType,
        SemanticType resultType, Int128 first, Int128 second, bool isWrapping, out ConstantFoldError error)
    {
        error = ConstantFoldError.None;
        IntegerFacts? Operand = IntegerFacts.Of(NumericTypes.GetLibraryType(operandType)!);
        IntegerFacts? Result = (NumericTypes.GetLibraryType(resultType) is LibraryType Type) ? IntegerFacts.Of(Type)
            : null;
        if (Operand == null)
        {
            return null;
        }

        int ShiftCount = (int)(second & (Operand.BitCount - 1));
        switch (operation)
        {
            case IntrinsicOperation.Plus:
                return ConstantValue.FromInteger(first);
            case IntrinsicOperation.Negate:
                return CheckFits(-first, Result, isWrapping, out error);
            case IntrinsicOperation.Complement:
                return ConstantValue.FromInteger(Wrap(~first, Operand));
            case IntrinsicOperation.Add:
                return CheckFits(first + second, Result, isWrapping, out error);
            case IntrinsicOperation.Subtract:
                return CheckFits(first - second, Result, isWrapping, out error);
            case IntrinsicOperation.Multiply:
                return CheckFits(first * second, Result, isWrapping, out error);
            case IntrinsicOperation.Divide:
            case IntrinsicOperation.Remainder:
                if (second == 0)
                {
                    error = ConstantFoldError.DivisionByZero;
                    return null;
                }
                /* As the C# standard has it, a remainder overflows exactly when the quotient of the same values does,
                 * which only MinValue % -1 of int and long can; wrapped around, it is 0. */
                ConstantValue? Quotient = CheckFits(first / second, Result, isWrapping, out error);
                return ((Quotient == null) || (operation == IntrinsicOperation.Divide)) ? Quotient
                    : ConstantValue.FromInteger(first % second);
            case IntrinsicOperation.And:
                return ConstantValue.FromInteger(Wrap(first & second, Operand));
            case IntrinsicOperation.Or:
                return ConstantValue.FromInteger(Wrap(first | second, Operand));
            case IntrinsicOperation.Xor:
                return ConstantValue.FromInteger(Wrap(first ^ second, Operand));
            case IntrinsicOperation.ShiftLeft:
                return ConstantValue.FromInteger(Wrap(first << ShiftCount, Operand));
            case IntrinsicOperation.ShiftRight:
                return ConstantValue.FromInteger(first >> ShiftCount);
            case IntrinsicOperation.ShiftRightUnsigned:
                Int128 Bits = first & ((Int128.One << Operand.BitCount) - 1);
                return ConstantValue.FromInteger(Wrap(Bits >> ShiftCount, Operand));
            default:
                return FoldComparison(operation, first.CompareTo(second));
        }
    }

    /* The operators C# gives enums, on their values, ints: E + U, U + E, E - E, E - U, U - E, the bitwise ones, ~
     * and the comparisons. A sum or difference outside int is an error, or wraps around to fit when isWrapping. */
    private static ConstantValue? FoldEnumeration(OverloadableOperator enumOperator, Int128 first, Int128? second,
        bool isWrapping, out ConstantFoldError error)
    {
        error = ConstantFoldError.None;
        IntegerFacts Values = IntegerFacts.Of(LibraryTypes.Int32)!;
        Int128 Other = second ?? 0;
        return enumOperator switch
        {
            OverloadableOperator.Addition => CheckFits(first + Other, Values, isWrapping, out error),
            OverloadableOperator.Subtraction => CheckFits(first - Other, Values, isWrapping, out error),
            OverloadableOperator.BitwiseAnd => ConstantValue.FromInteger(first & Other),
            OverloadableOperator.BitwiseOr => ConstantValue.FromInteger(first | Other),
            OverloadableOperator.BitwiseXor => ConstantValue.FromInteger(first ^ Other),
            OverloadableOperator.BitwiseComplement => ConstantValue.FromInteger(~first),
            OverloadableOperator.Equals => ConstantValue.FromBoolean(first == Other),
            OverloadableOperator.NotEquals => ConstantValue.FromBoolean(first != Other),
            OverloadableOperator.LessThan => ConstantValue.FromBoolean(first < Other),
            OverloadableOperator.LargerThan => ConstantValue.FromBoolean(first > Other),
            OverloadableOperator.LessThanOrEqual => ConstantValue.FromBoolean(first <= Other),
            OverloadableOperator.LargerOrEqual => ConstantValue.FromBoolean(first >= Other),
            _ => null
        };
    }

    /* The library's operations on decimals, through TwoIntDecimal, which is what the runtime computes. */
    private static ConstantValue? FoldDecimal(IntrinsicOperation operation, TwoIntDecimal first,
        TwoIntDecimal? second)
    {
        TwoIntDecimal Other = second ?? TwoIntDecimal.Zero;
        return operation switch
        {
            IntrinsicOperation.Plus => ConstantValue.FromDecimal(first),
            IntrinsicOperation.Negate => ConstantValue.FromDecimal(-first),
            IntrinsicOperation.Add => ConstantValue.FromDecimal(first + Other),
            IntrinsicOperation.Subtract => ConstantValue.FromDecimal(first - Other),
            IntrinsicOperation.Multiply => ConstantValue.FromDecimal(first * Other),
            IntrinsicOperation.Divide => ConstantValue.FromDecimal(first / Other),
            IntrinsicOperation.Remainder => ConstantValue.FromDecimal(first % Other),
            IntrinsicOperation.Equal => ConstantValue.FromBoolean(first == Other),
            IntrinsicOperation.NotEqual => ConstantValue.FromBoolean(first != Other),
            IntrinsicOperation.LessThan => ConstantValue.FromBoolean(first < Other),
            IntrinsicOperation.GreaterThan => ConstantValue.FromBoolean(first > Other),
            IntrinsicOperation.LessThanOrEqual => ConstantValue.FromBoolean(first <= Other),
            IntrinsicOperation.GreaterThanOrEqual => ConstantValue.FromBoolean(first >= Other),
            _ => null
        };
    }

    private static ConstantValue? FoldBoolean(IntrinsicOperation operation, bool first, bool second)
    {
        return operation switch
        {
            IntrinsicOperation.Not => ConstantValue.FromBoolean(!first),
            IntrinsicOperation.And => ConstantValue.FromBoolean(first & second),
            IntrinsicOperation.Or => ConstantValue.FromBoolean(first | second),
            IntrinsicOperation.Xor => ConstantValue.FromBoolean(first ^ second),
            IntrinsicOperation.Equal => ConstantValue.FromBoolean(first == second),
            IntrinsicOperation.NotEqual => ConstantValue.FromBoolean(first != second),
            _ => null
        };
    }

    /* The library's string operators written in KGVL which C# makes constants of, on constant strings, null among
     * them: null is concatenated as the empty string, as in C#. */
    private static ConstantValue? FoldWellKnownString(WellKnownMember member, string? first, string? second)
    {
        return member switch
        {
            WellKnownMember.StringConcatenation => ConstantValue.FromString((first ?? string.Empty)
                + (second ?? string.Empty)),
            WellKnownMember.StringInequality => ConstantValue.FromBoolean(first != second),
            _ => null
        };
    }

    /* The library's builtin string equality, on constant strings, null among them. */
    private static ConstantValue? FoldStringEquality(IntrinsicOperation operation, string? first, string? second)
    {
        return operation switch
        {
            IntrinsicOperation.Equal => ConstantValue.FromBoolean(first == second),
            IntrinsicOperation.NotEqual => ConstantValue.FromBoolean(first != second),
            _ => null
        };
    }

    private static ConstantValue? FoldComparison(IntrinsicOperation operation, int comparison)
    {
        return operation switch
        {
            IntrinsicOperation.Equal => ConstantValue.FromBoolean(comparison == 0),
            IntrinsicOperation.NotEqual => ConstantValue.FromBoolean(comparison != 0),
            IntrinsicOperation.LessThan => ConstantValue.FromBoolean(comparison < 0),
            IntrinsicOperation.GreaterThan => ConstantValue.FromBoolean(comparison > 0),
            IntrinsicOperation.LessThanOrEqual => ConstantValue.FromBoolean(comparison <= 0),
            IntrinsicOperation.GreaterThanOrEqual => ConstantValue.FromBoolean(comparison >= 0),
            _ => null
        };
    }

    /* An integer result, which has to fit its type, as a constant's does in C#; with isWrapping, as inside
     * "unchecked", one which does not is wrapped around to fit instead. */
    private static ConstantValue? CheckFits(Int128 value, IntegerFacts? type, bool isWrapping,
        out ConstantFoldError error)
    {
        error = ConstantFoldError.None;
        if ((type == null) || ((value >= type.Minimum) && (value <= type.Maximum)))
        {
            return ConstantValue.FromInteger(value);
        }
        if (isWrapping)
        {
            return ConstantValue.FromInteger(Wrap(value, type));
        }
        error = ConstantFoldError.Overflow;
        return null;
    }

    /* A value kept to an integer type's width, as its bits would be. */
    private static Int128 Wrap(Int128 value, IntegerFacts type)
    {
        Int128 Mask = (Int128.One << type.BitCount) - 1;
        return ((value - type.Minimum) & Mask) + type.Minimum;
    }

    /* A value kept to the width of an integer type or char, which holds what ushort does. */
    private static Int128 WrapTo(Int128 value, LibraryType integerType)
    {
        LibraryType Stored = (integerType == LibraryTypes.Char) ? LibraryTypes.UInt16 : integerType;
        IntegerFacts Facts = IntegerFacts.Of(Stored) ?? throw new ArgumentException(
            $"\"{integerType}\" is neither an integer type nor char.", nameof(integerType));
        return Wrap(value, Facts);
    }

    private static ConstantValue? FoldWideningNumeric(ConstantValue value, SemanticType target)
    {
        if ((value.Kind != ConstantValueKind.Integer) && (value.Kind != ConstantValueKind.Char))
        {
            return null;
        }
        if (NumericTypes.IsLibraryType(target, LibraryTypes.Decimal))
        {
            /* Only the 8 and 16 bit integers and char convert to a decimal implicitly, so the value
             * fits an int. */
            return ConstantValue.FromDecimal(new TwoIntDecimal((int)value.Integer));
        }
        return NumericTypes.IsInteger(target) ? ConstantValue.FromInteger(value.Integer) : null;
    }
}
