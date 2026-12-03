using System.Globalization;
using System.Text;
using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Library.Bindings;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Generation;

/* Works out the messages the compiler writes into commands, and the values known when compiling which constants
 * are not: the text components, builders and colours the standard library's builtin text functions make, and the
 * components interpolated strings are made into, as spec/text.md says a component is worked out by the compiler
 * and written into the command itself. Constants are as the constant folder worked them out. A value which cannot
 * be worked out, as one read from a variable, gives nothing, for the caller to report.
 *
 * An interpolated string made into a component holds each run of its text, and each of its values, as a part: a
 * value of the type TextComponent as the component it is, with its own style, and any other as the text its
 * ToString gives, as spec/text.md says: a constant's, as an int's digits, a bool's True or False, a char itself and
 * an enum's value the name of its constant; an interpolated string's, as its parts' texts one after another; and
 * that of a value known when compiling whose type does not declare ToString, the full name of the type, as Object's
 * ToString gives it, a conversion which keeps the value, as one to object, looked through. A null is nothing.
 * While a message is worked out, an int or a bool worked out when the datapack runs, which is not known when
 * compiling, is put in by a part reading it when the command sending the message runs, which the message's lowering
 * gives; a string holding such values, as an interpolated string does, is known as the parts showing it
 * (RunTimeTextValue), and is plain text where it is a component's text or is made one. Values are worked out in the
 * order C# works them out: a call's receiver, then its arguments in the order they are written, so that the values
 * worked out when the datapack runs are met in that order too.
 *
 * What a value works out to is a string, a RunTimeTextValue, an integer, a bool, a TextColorValue, a
 * TextComponentValue, a TextBuilderValue, a list for an array, or null for a value known to be null. A builder made
 * and changed in one expression is worked out as the component it holds, nothing else seeing it change.
 *
 * A message made only of values known when compiling may still be one no command can hold: a colour of an amount
 * out of range, which making throws, or a component made with a null where text or a component is needed; and a
 * value put into a message as its text may be one the compiler does not put in. Its problem is kept, as the message
 * saying what is wrong, for the caller to report in place of the message not being one the compiler writes. Such a
 * problem ends the evaluation at once, so it is the only one found. */
internal sealed class ValueEvaluator
{
    // Private fields.
    private readonly ErrorRepository _errorCreator;
    private ErrorCreateOptions? _problem;

    /* The part a message shows an int or a bool worked out when the datapack runs with, while a message is worked
     * out, and null otherwise. */
    private Func<BoundExpression, TextComponentValue>? _runTimePart;


    // Constructors.
    internal ValueEvaluator(ErrorRepository errorCreator)
    {
        _errorCreator = errorCreator ?? throw new ArgumentNullException(nameof(errorCreator));
    }


    // Internal methods.
    /* The message a call sends, as a text component known when compiling but for the values its parts read when
     * the command sending it runs, or false when it is not one the compiler writes. The function given gives the
     * part of each int or bool worked out when the datapack runs which the message puts in as its text, each asked
     * for once, in the order C# works them out. The problem is what is wrong with the message when the compiler can
     * tell, and null otherwise. */
    internal bool TryGetMessage(BoundExpression expression,
        Func<BoundExpression, TextComponentValue> runTimePart,
        out TextComponentValue? message,
        out ErrorCreateOptions? problem)
    {
        ArgumentNullException.ThrowIfNull(expression, nameof(expression));
        ArgumentNullException.ThrowIfNull(runTimePart, nameof(runTimePart));

        _problem = null;
        _runTimePart = runTimePart;
        try
        {
            bool IsKnown = TryGetComponent(expression, out message);
            problem = IsKnown ? null : _problem;
            return IsKnown;
        }
        finally
        {
            _runTimePart = null;
        }
    }

    internal bool TryEvaluate(BoundExpression expression, out object? value)
    {
        ArgumentNullException.ThrowIfNull(expression, nameof(expression));

        value = null;
        if (expression.ConstantValue is ConstantValue Constant)
        {
            return TryEvaluateConstant(Constant, out value);
        }
        switch (expression)
        {
            case BoundConversion Conversion:
                return TryEvaluateConversion(Conversion, out value);

            case BoundCall Call when Call.Function.Intrinsic is IntrinsicOperation Operation:
                return TryEvaluateCall(Call, Operation, out value);

            case BoundPropertyAccess { Accessor.Intrinsic: IntrinsicOperation Operation } Property:
                return TryEvaluateProperty(Property, Operation, out value);

            case BoundBinaryOperator { Method.Intrinsic: IntrinsicOperation.TextJoin } Join:
                if (TryGetComponent(Join.Left, out TextComponentValue? First)
                    && TryGetComponent(Join.Right, out TextComponentValue? Second))
                {
                    value = TextComponentValue.Join(First!, Second!);
                    return true;
                }
                return false;

            case BoundInterpolatedComponent Interpolated:
                return TryEvaluateInterpolated(Interpolated, out value);

            case BoundInterpolatedString Interpolation:
                return TryGetInterpolatedText(Interpolation, out value);

            case BoundArrayCreation Array:
                List<object?> Elements = new();
                foreach (BoundExpression Element in Array.Elements)
                {
                    if (!TryEvaluate(Element, out object? ElementValue))
                    {
                        return false;
                    }
                    Elements.Add(ElementValue);
                }
                value = Elements;
                return true;

            default:
                return false;
        }
    }

    /* A text component the value works out to, or false when it is not one known when compiling, or is known to be
     * null, which is a problem. */
    internal bool TryGetComponent(BoundExpression expression, out TextComponentValue? component)
    {
        ArgumentNullException.ThrowIfNull(expression, nameof(expression));

        component = null;
        if (!TryEvaluate(expression, out object? Value))
        {
            return false;
        }
        if (Value is not TextComponentValue Found)
        {
            if (Value == null)
            {
                _problem = _errorCreator.MessageHasNull.CreateOptions();
            }
            return false;
        }
        component = Found;
        return true;
    }


    // Private static methods.
    private static bool TryEvaluateConstant(ConstantValue constant, out object? value)
    {
        value = constant.Kind switch
        {
            ConstantValueKind.String => constant.Text,
            ConstantValueKind.Integer => constant.Integer,
            ConstantValueKind.Boolean => constant.Boolean,
            _ => null
        };
        return (value != null) || (constant.Kind == ConstantValueKind.Null);
    }

    /* A text component, or the component a builder holds. */
    private static TextComponentValue? AsComponent(object? value)
    {
        return value switch
        {
            TextComponentValue Component => Component,
            TextBuilderValue Builder => Builder.Component,
            _ => null
        };
    }

    /* Plain text of a string, or of one known but for values worked out when the datapack runs: a component with
     * no text of its own holding the parts showing it, which the game shows after its own text, each as it is in
     * every style it does not set. */
    private static TextComponentValue AsPlainText(object text)
    {
        return (text is RunTimeTextValue RunTime)
            ? TextComponentValue.PlainText(string.Empty) with { Parts = RunTime.Parts }
            : TextComponentValue.PlainText((string)text);
    }

    /* The enum a type is, or null when it is no enum. */
    private static PackEnumeration? GetEnum(SemanticType? type)
    {
        return (type as DeclaredType)?.Declaration as PackEnumeration;
    }

    /* The text of an enum's value, as its ToString gives it: the name of the enum's constant of that value, the
     * first declared where several have it, which C# leaves open, or the value's digits where none has it. */
    private static string GetEnumText(PackEnumeration enumeration, Int128 value)
    {
        PackEnumerationConstant? Named = enumeration.Constants.FirstOrDefault(
            constant => (constant.Value != null) && (constant.Value.Integer == value));
        return Named?.Name ?? value.ToString(CultureInfo.InvariantCulture);
    }

    /* The full name of a known value's type, as Object's ToString gives it, when the value is of one of the
     * library's text types, which its kind tells, the type is that one, and it does not declare ToString; null
     * otherwise. */
    private static string? GetObjectText(object known, SemanticType? type)
    {
        LibraryType? KnownType = known switch
        {
            TextComponentValue => LibraryTypes.TextComponent,
            TextBuilderValue => LibraryTypes.TextComponentBuilder,
            TextColorValue => LibraryTypes.TextColor,
            _ => null
        };
        if ((KnownType == null) || (type is not DeclaredType Declared) || (Declared.LibraryType != KnownType)
            || (Declared.Declaration is not IPackFunctionHolder Holder))
        {
            return null;
        }
        bool IsToStringDeclared = Holder.Functions.Any(function => (function.Parameters.Count == 0)
            && (function.SelfIdentifier.SourceCodeName == LibraryMemberNames.TO_STRING));
        return IsToStringDeclared ? null : KnownType.FullName;
    }

    /* The same kind of value as another, holding a component: a builder for a builder. */
    private static object Rewrap(object? original, TextComponentValue component)
    {
        return (original is TextBuilderValue) ? new TextBuilderValue(component) : component;
    }

    /* Whether an operation changes one thing of a component or a builder, which its one argument gives. */
    private static bool IsStyleChange(IntrinsicOperation operation)
    {
        return operation is IntrinsicOperation.TextSetColor or IntrinsicOperation.TextSetBold
            or IntrinsicOperation.TextSetItalic or IntrinsicOperation.TextSetUnderlined
            or IntrinsicOperation.TextSetStrikethrough or IntrinsicOperation.TextSetObfuscated
            or IntrinsicOperation.TextSetInsertion or IntrinsicOperation.TextSetFallback;
    }

    /* Whether a call making a component or a builder is given a null where it needs text or a component: as what
     * it is called on, as an argument, or in an array given as one. What a style change changes may be null, which
     * makes it as the parent's. */
    private static bool IsMadeWithNull(BoundCall call, IntrinsicOperation operation, object? receiver,
        List<object?> arguments)
    {
        bool IsComponentMade = (call.Type is DeclaredType Made)
            && ((Made.LibraryType == LibraryTypes.TextComponent)
                || (Made.LibraryType == LibraryTypes.TextComponentBuilder));
        bool IsReceiverNull = (call.Receiver != null) && (receiver == null);
        bool IsArgumentNull = !IsStyleChange(operation) && arguments.Any(argument => (argument == null)
            || ((argument is List<object?> Elements) && Elements.Contains(null)));
        return IsComponentMade && (IsReceiverNull || IsArgumentNull);
    }

    /* A component with one thing changed, as the operation changes it, to the value given, which may be null, or
     * false when the value is not of the kind the thing takes. A fallback belongs to a translated text only, and
     * any other component keeps none. */
    private static bool TryChange(TextComponentValue component, IntrinsicOperation operation, object? value,
        out TextComponentValue? changed)
    {
        TextStyle Style = component.Style;
        changed = (operation, value) switch
        {
            (IntrinsicOperation.TextSetColor, null or TextColorValue)
                => component with { Style = Style with { Color = (TextColorValue?)value } },
            (IntrinsicOperation.TextSetBold, null or bool)
                => component with { Style = Style with { IsBold = (bool?)value } },
            (IntrinsicOperation.TextSetItalic, null or bool)
                => component with { Style = Style with { IsItalic = (bool?)value } },
            (IntrinsicOperation.TextSetUnderlined, null or bool)
                => component with { Style = Style with { IsUnderlined = (bool?)value } },
            (IntrinsicOperation.TextSetStrikethrough, null or bool)
                => component with { Style = Style with { IsStrikethrough = (bool?)value } },
            (IntrinsicOperation.TextSetObfuscated, null or bool)
                => component with { Style = Style with { IsObfuscated = (bool?)value } },
            (IntrinsicOperation.TextSetInsertion, null or string)
                => component with { Style = Style with { Insertion = (string?)value } },
            (IntrinsicOperation.TextSetFallback, null or string) => (component.Kind == TextContentKind.Translatable)
                ? component with { Fallback = (string?)value } : component,
            _ => null
        };
        return changed != null;
    }


    // Private methods.
    /* Through a conversion: a string made a component of plain text by the library's conversion, a value put in a
     * Nullable, which holds it as it is, and the conversions which leave a value as it is. */
    private bool TryEvaluateConversion(BoundConversion conversion, out object? value)
    {
        value = null;
        if (!TryEvaluate(conversion.Operand, out object? Operand))
        {
            return false;
        }
        switch (conversion.Conversion.Kind)
        {
            case ConversionKind.ImplicitUserDefined when conversion.Conversion.Method?.Intrinsic
                == IntrinsicOperation.TextFromString:
                if (Operand is not (string or RunTimeTextValue))
                {
                    if (Operand == null)
                    {
                        _problem = _errorCreator.MessageHasNull.CreateOptions();
                    }
                    return false;
                }
                value = AsPlainText(Operand);
                return true;

            case ConversionKind.Identity or ConversionKind.ImplicitReference or ConversionKind.ImplicitNullable
                or ConversionKind.NullLiteral:
                value = Operand;
                return true;

            default:
                return false;
        }
    }

    /* An interpolated string made a component part by part: a component with no text and no style of its own,
     * holding its parts in order, each run of text as plain text, each value of the type TextComponent as it is,
     * with its own style, and each other value as its text, a null being nothing. */
    private bool TryEvaluateInterpolated(BoundInterpolatedComponent interpolated, out object? value)
    {
        value = null;
        List<TextComponentValue> Parts = new();
        foreach (BoundExpression Part in interpolated.Parts)
        {
            bool IsComponent = (Part.Type is DeclaredType PartType)
                && (PartType.LibraryType == LibraryTypes.TextComponent);
            object? PartValue;
            if (!(IsComponent ? TryEvaluate(Part, out PartValue) : TryGetText(Part, out PartValue)))
            {
                return false;
            }
            switch (PartValue)
            {
                case TextComponentValue Component:
                    Parts.Add(Component);
                    break;

                case string Text:
                    Parts.Add(TextComponentValue.PlainText(Text));
                    break;

                case RunTimeTextValue RunTime:
                    Parts.AddRange(RunTime.Parts);
                    break;

                case null:
                    break;

                default:
                    return false;
            }
        }
        value = TextComponentValue.PlainText(string.Empty) with { Parts = Parts.ToArray() };
        return true;
    }

    /* Values put into a message as their text. */
    /* The text a value is put in as, as its ToString gives it: a string; a RunTimeTextValue, for a value worked out
     * when the datapack runs; or null for nothing, as a null is put in. A conversion which keeps the value, as one
     * to object, is looked through, the value's own type deciding its text. An int or a bool which is not known
     * when compiling is worked out when the datapack runs, shown by the part the message's lowering gives, and is
     * not known while no message is being worked out. Any other value is a problem. */
    private bool TryGetText(BoundExpression value, out object? text)
    {
        text = null;
        BoundExpression Value = value;
        while ((Value.ConstantValue == null) && (Value is BoundConversion { Conversion.Kind: ConversionKind.Identity
            or ConversionKind.ImplicitReference or ConversionKind.Boxing or ConversionKind.ImplicitNullable } Kept))
        {
            Value = Kept.Operand;
        }
        if (Value.ConstantValue is ConstantValue Constant)
        {
            return TryGetConstantText(Constant, Value.Type, out text);
        }
        if (Value is BoundInterpolatedString Interpolation)
        {
            return TryGetInterpolatedText(Interpolation, out text);
        }
        if (TryEvaluateKnown(Value, out object? Known))
        {
            return TryGetKnownText(Known, Value.Type, out text);
        }
        if (_problem != null)
        {
            return false;
        }
        if (FunctionRegisters.IsKeptInScore(Value.Type))
        {
            if (_runTimePart == null)
            {
                return false;
            }
            text = new RunTimeTextValue(new[] { _runTimePart(Value) });
            return true;
        }
        _problem = _errorCreator.MessageValueNotGenerated.CreateOptions();
        return false;
    }

    /* A constant's text, as its type's ToString gives it: a string itself, an integer's digits, a char itself, a
     * bool's True or False, a decimal's digits, as TwoIntDecimal writes them, and an enum's value the name of its
     * constant; null for a null, which is nothing. */
    private bool TryGetConstantText(ConstantValue constant, SemanticType? type, out object? text)
    {
        PackEnumeration? Enumeration = GetEnum(type);
        text = constant.Kind switch
        {
            ConstantValueKind.String => constant.Text,
            ConstantValueKind.Char => ((char)constant.Integer).ToString(),
            ConstantValueKind.Boolean => constant.Boolean ? KGVL.BOOLEAN_TRUE_TEXT : KGVL.BOOLEAN_FALSE_TEXT,
            ConstantValueKind.Decimal => constant.Decimal.ToString(),
            ConstantValueKind.Integer when Enumeration != null => GetEnumText(Enumeration, constant.Integer),
            ConstantValueKind.Integer => constant.Integer.ToString(CultureInfo.InvariantCulture),
            _ => null
        };
        if ((text == null) && (constant.Kind != ConstantValueKind.Null))
        {
            _problem = _errorCreator.MessageValueNotGenerated.CreateOptions();
            return false;
        }
        return true;
    }

    /* The text of a value known when compiling which is no constant, as its ToString gives it: a string itself, an
     * integer's digits, an enum's value the name of its constant, and a component, a builder or a colour the full
     * name of its type; null for a null, which is nothing. Any other value is a problem. */
    private bool TryGetKnownText(object? known, SemanticType? type, out object? text)
    {
        PackEnumeration? Enumeration = GetEnum(type);
        text = known switch
        {
            null => null,
            string Text => Text,
            Int128 Integer when Enumeration != null => GetEnumText(Enumeration, Integer),
            Int128 Integer => Integer.ToString(CultureInfo.InvariantCulture),
            _ => GetObjectText(known, type)
        };
        if ((text == null) && (known != null))
        {
            _problem = _errorCreator.MessageValueNotGenerated.CreateOptions();
            return false;
        }
        return true;
    }

    /* An interpolated string's text, its parts' texts one after another: a string when each is known when
     * compiling, and otherwise the parts showing it, each run of text known when compiling one part. */
    private bool TryGetInterpolatedText(BoundInterpolatedString interpolation, out object? text)
    {
        text = null;
        List<TextComponentValue> Parts = new();
        StringBuilder Known = new();
        foreach (BoundExpression Part in interpolation.Parts)
        {
            if (!TryGetText(Part, out object? PartText))
            {
                return false;
            }
            IEnumerable<TextComponentValue> Pieces = PartText switch
            {
                string Text => new[] { TextComponentValue.PlainText(Text) },
                RunTimeTextValue RunTime => RunTime.Parts,
                _ => Array.Empty<TextComponentValue>()
            };
            foreach (TextComponentValue Piece in Pieces)
            {
                if (Piece.Kind == TextContentKind.Text)
                {
                    Known.Append(Piece.Content);
                    continue;
                }
                if (Known.Length > 0)
                {
                    Parts.Add(TextComponentValue.PlainText(Known.ToString()));
                    Known.Clear();
                }
                Parts.Add(Piece);
            }
        }
        if (Parts.Count == 0)
        {
            text = Known.ToString();
            return true;
        }
        if (Known.Length > 0)
        {
            Parts.Add(TextComponentValue.PlainText(Known.ToString()));
        }
        text = new RunTimeTextValue(Parts);
        return true;
    }

    /* A value worked out only from what is known when compiling, as it is when nothing in it is worked out when the
     * datapack runs, or false when something is. */
    private bool TryEvaluateKnown(BoundExpression expression, out object? value)
    {
        Func<BoundExpression, TextComponentValue>? RunTimePart = _runTimePart;
        _runTimePart = null;
        try
        {
            return TryEvaluate(expression, out value);
        }
        finally
        {
            _runTimePart = RunTimePart;
        }
    }

    /* Functions and properties. */
    /* A call to one of the library's builtin text functions, the receiver and every argument worked out, in the
     * order C# works them out. */
    private bool TryEvaluateCall(BoundCall call, IntrinsicOperation operation, out object? value)
    {
        value = null;
        object? Receiver = null;
        if ((call.Receiver != null) && !TryEvaluate(call.Receiver, out Receiver))
        {
            return false;
        }
        object?[] ArgumentValues = new object?[call.Arguments.Count];
        foreach (int Position in call.RunOrder)
        {
            if (!TryEvaluate(call.Arguments[Position], out ArgumentValues[Position]))
            {
                return false;
            }
        }
        List<object?> Arguments = ArgumentValues.ToList();

        if (IsMadeWithNull(call, operation, Receiver, Arguments))
        {
            _problem = _errorCreator.MessageHasNull.CreateOptions();
            return false;
        }

        bool IsBuilderMade = (call.Type is DeclaredType Made)
            && (Made.LibraryType == LibraryTypes.TextComponentBuilder);
        switch (operation)
        {
            case IntrinsicOperation.TextCreateEmpty:
                TextComponentValue Empty = TextComponentValue.PlainText(string.Empty);
                value = IsBuilderMade ? new TextBuilderValue(Empty) : Empty;
                return true;

            case IntrinsicOperation.TextCreate when Arguments[0] is string or RunTimeTextValue:
                TextComponentValue Created = AsPlainText(Arguments[0]!);
                if (Arguments.Count > 1)
                {
                    if (Arguments[1] is not TextColorValue Color)
                    {
                        return false;
                    }
                    Created = Created with { Style = Created.Style with { Color = Color } };
                }
                value = IsBuilderMade ? new TextBuilderValue(Created) : Created;
                return true;

            case IntrinsicOperation.TextCreateTranslatable when (Arguments[0] is string Key)
                && (Arguments[1] is List<object?> Parts) && Parts.All(part => part is TextComponentValue):
                value = TextComponentValue.Translatable(Key, Parts.Cast<TextComponentValue>().ToArray());
                return true;

            case IntrinsicOperation.TextCreateKeybind when Arguments[0] is string KeybindKey:
                value = TextComponentValue.Keybind(KeybindKey);
                return true;

            case IntrinsicOperation when IsStyleChange(operation):
                if ((AsComponent(Receiver) is not TextComponentValue Changed)
                    || !TryChange(Changed, operation, Arguments[0], out TextComponentValue? Result))
                {
                    return false;
                }
                value = Rewrap(Receiver, Result!);
                return true;

            case IntrinsicOperation.TextAppend when (Receiver is TextBuilderValue Builder)
                && (Arguments[0] is TextComponentValue Part):
                value = new TextBuilderValue(Builder.Component.WithPart(Part));
                return true;

            case IntrinsicOperation.TextToBuilder when Receiver is TextComponentValue Component:
                value = new TextBuilderValue(Component);
                return true;

            case IntrinsicOperation.TextBuild when Receiver is TextBuilderValue Built:
                value = Built.Component;
                return true;

            case IntrinsicOperation.ColorCreate when Arguments.All(argument => argument is Int128):
                int OutOfRange = Arguments.FindIndex(argument => ((Int128)argument! < 0)
                    || ((Int128)argument! > TextColorValue.MAX_AMOUNT));
                if (OutOfRange != -1)
                {
                    _problem = _errorCreator.ColorAmountOutOfRange.CreateOptions(
                        MemberRelations.GetQualifiedDisplayName(call.Function), Arguments[OutOfRange]!,
                        call.Function.Parameters[OutOfRange]!.SelfIdentifier.SourceCodeName,
                        TextColorValue.MAX_AMOUNT, LibraryTypes.ArgumentOutOfRangeException.Name);
                    return false;
                }
                value = TextColorValue.FromAmounts((int)(Int128)Arguments[0]!, (int)(Int128)Arguments[1]!,
                    (int)(Int128)Arguments[2]!);
                return true;

            default:
                return false;
        }
    }

    /* A builtin property: the empty component, one of the game's named colours, or a colour's amounts. */
    private bool TryEvaluateProperty(BoundPropertyAccess property, IntrinsicOperation operation, out object? value)
    {
        value = null;
        if (operation == IntrinsicOperation.TextCreateEmpty)
        {
            value = TextComponentValue.PlainText(string.Empty);
            return true;
        }
        if (operation == IntrinsicOperation.ColorNamed)
        {
            int? Rgb = TextBindings.GetNamedColor(property.Property.SelfIdentifier.SourceCodeName);
            value = (Rgb == null) ? null : new TextColorValue(Rgb.Value);
            return value != null;
        }
        if ((property.Receiver == null) || !TryEvaluate(property.Receiver, out object? Receiver)
            || (Receiver is not TextColorValue Color))
        {
            return false;
        }
        value = operation switch
        {
            IntrinsicOperation.ColorRed => (Int128)Color.Red,
            IntrinsicOperation.ColorGreen => (Int128)Color.Green,
            IntrinsicOperation.ColorBlue => (Int128)Color.Blue,
            _ => null
        };
        return value != null;
    }
}
