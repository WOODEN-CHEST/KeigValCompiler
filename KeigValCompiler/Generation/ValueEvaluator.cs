using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Library.Bindings;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Generation;

/* Works out the values known when compiling which constants are not: the text components, builders and colours the
 * standard library's builtin text functions make from values known when compiling, and the components interpolated
 * strings are made into from runs of text, strings and such components, as spec/text.md says a component made only
 * of such values is worked out by the compiler and written into the command itself. Constants are as the constant
 * folder worked them out. A value which cannot be worked out, as one read from a variable, gives nothing, for the
 * caller to report.
 *
 * What a value works out to is a string, an integer, a bool, a TextColorValue, a TextComponentValue, a
 * TextBuilderValue, a list for an array, or null for a value known to be null. A builder made and changed in one
 * expression is worked out as the component it holds, nothing else seeing it change.
 *
 * A value made only of values known when compiling may still be one no command can hold: a colour of an amount out
 * of range, which making throws, or a component made with a null where text or a component is needed. Its problem
 * is kept, as the message saying what is wrong, for the caller to report in place of the value being unknown. Such
 * a problem ends the evaluation at once, so it is the only one found. */
internal sealed class ValueEvaluator
{
    // Private fields.
    private readonly ErrorRepository _errorCreator;
    private ErrorCreateOptions? _problem;


    // Constructors.
    internal ValueEvaluator(ErrorRepository errorCreator)
    {
        _errorCreator = errorCreator ?? throw new ArgumentNullException(nameof(errorCreator));
    }


    // Internal methods.
    /* The message a call sends, as a text component known when compiling, or false when it is not one. The problem
     * is what is wrong with it when it is made of values known when compiling, and null when it is not known. */
    internal bool TryGetMessage(BoundExpression expression, out TextComponentValue? message,
        out ErrorCreateOptions? problem)
    {
        ArgumentNullException.ThrowIfNull(expression, nameof(expression));

        _problem = null;
        bool IsKnown = TryGetComponent(expression, out message);
        problem = IsKnown ? null : _problem;
        return IsKnown;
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
                if (Operand is not string Text)
                {
                    if (Operand == null)
                    {
                        _problem = _errorCreator.MessageHasNull.CreateOptions();
                    }
                    return false;
                }
                value = TextComponentValue.PlainText(Text);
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
     * holding its parts in order, each run of text and each string as plain text, and each value of the type
     * TextComponent as it is, with its own style. Any other value is put in as its text, which is not worked out
     * here, and a null, which no command can hold, is a problem. */
    private bool TryEvaluateInterpolated(BoundInterpolatedComponent interpolated, out object? value)
    {
        value = null;
        List<TextComponentValue> Parts = new();
        foreach (BoundExpression Part in interpolated.Parts)
        {
            if (!TryEvaluate(Part, out object? PartValue))
            {
                return false;
            }
            bool IsComponent = (Part.Type is DeclaredType PartType)
                && (PartType.LibraryType == LibraryTypes.TextComponent);
            switch (PartValue)
            {
                case string Text:
                    Parts.Add(TextComponentValue.PlainText(Text));
                    break;

                case TextComponentValue Component when IsComponent:
                    Parts.Add(Component);
                    break;

                case null:
                    _problem = _errorCreator.MessageHasNull.CreateOptions();
                    return false;

                default:
                    return false;
            }
        }
        value = TextComponentValue.PlainText(string.Empty) with { Parts = Parts.ToArray() };
        return true;
    }

    /* A call to one of the library's builtin text functions, every argument and the receiver worked out. */
    private bool TryEvaluateCall(BoundCall call, IntrinsicOperation operation, out object? value)
    {
        value = null;
        List<object?> Arguments = new();
        foreach (BoundExpression Argument in call.Arguments)
        {
            if (!TryEvaluate(Argument, out object? ArgumentValue))
            {
                return false;
            }
            Arguments.Add(ArgumentValue);
        }
        object? Receiver = null;
        if ((call.Receiver != null) && !TryEvaluate(call.Receiver, out Receiver))
        {
            return false;
        }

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

            case IntrinsicOperation.TextCreate when Arguments[0] is string Text:
                TextComponentValue Created = TextComponentValue.PlainText(Text);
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
