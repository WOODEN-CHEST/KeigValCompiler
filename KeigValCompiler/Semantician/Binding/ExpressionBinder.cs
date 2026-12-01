using System.Text;
using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* Binds the values in a body: literals, names and member accesses, through the NameBinder, "this", "default"
 * and assignments, and converts a value to the type it is needed as, as C# does, reporting a conversion which
 * does not exist as C# reports it. A kind of value not bound yet becomes a BoundNotYetSupported, which counts as
 * having errors, so that nothing around it is reported.
 *
 * Binding a name may give what is not a value: a type or a namespace, which may stand before a '.', or a
 * property, whose accessor depends on whether it is read or given a value. A value read is checked for that:
 * a type or namespace is reported, and a property is read through its getter. A property's accessor is its own,
 * or, for an override declaring only some, the one it inherits, as in C#. */
internal sealed class ExpressionBinder
{
    // Private fields.
    private readonly BodyBinder _body;
    private PackResolutionContext Resolution => _body.Resolution;
    private ErrorRepository ErrorCreator => _body.Resolution.ErrorCreator;


    // Constructors.
    internal ExpressionBinder(BodyBinder body)
    {
        _body = body ?? throw new ArgumentNullException(nameof(body));
    }


    // Internal methods.
    /* What a value written in the body is, which may be a type or a namespace, before a '.', or a property not
     * yet read. */
    internal BoundExpression BindExpression(Statement syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax, nameof(syntax));

        return syntax switch
        {
            PrimitiveValueStatement Literal => BindLiteral(Literal),
            IdentifiableAccessStatement Name => _body.Names.BindSimpleName(Name),
            CompositeAccessStatement Chain => _body.Names.BindChain(Chain),
            ThisStatement This => BindThis(This),
            BaseStatement Base => BindBaseAlone(Base),
            DefaultStatement Default => BindDefault(Default),
            AssignmentStatement { Operator: AssignmentOperator.Assign } Assignment => BindAssignment(Assignment),
            AssignmentStatement { Operator: AssignmentOperator.NullCoalesceAssign } Assignment
                => BindNullCoalescingAssignment(Assignment),
            AssignmentStatement Compound => BindCompoundAssignment(Compound),
            TernaryStatement Ternary => BindConditional(Ternary),
            ThrowStatement Throw => BindThrowExpression(Throw),
            BinaryOperatorStatement { Operator: StatementOperator.NotNullOrElse } Coalescing
                => BindNullCoalescing(Coalescing),
            BinaryOperatorStatement { Operator: StatementOperator.ContinueIfNotNull } Access
                => BindConditionalAccess(Access),
            UnaryOperatorStatement { Operator: StatementOperator.Increment or StatementOperator.Decrement } Increment
                => BindIncrement(Increment),
            CastStatement Cast => BindCast(Cast),
            BinaryOperatorStatement { Operator: StatementOperator.IsCheck } Test => BindIs(Test),
            BinaryOperatorStatement { Operator: StatementOperator.AsCast } Test => BindAs(Test),
            BinaryOperatorStatement { Operator: StatementOperator.ConditionalAnd or StatementOperator.ConditionalOr }
                Logical => BindLogical(Logical),
            BinaryOperatorStatement Binary when GetOverloadableOperator(Binary.Operator) != null
                => BindBinary(Binary),
            UnaryOperatorStatement { Operator: StatementOperator.Negation or StatementOperator.UnaryPlus
                or StatementOperator.Not or StatementOperator.BitwiseComplement } Unary => BindUnary(Unary),
            InterpolatedStringStatement Interpolated => BindInterpolatedString(Interpolated),
            NamedFunctionCallStatement Call => _body.Calls.BindCall(_body.Names.BindCalledName(Call), Call),
            _ => new BoundNotYetSupported(syntax)
        };
    }

    /* A value written in the body, read. */
    internal BoundExpression BindValue(Statement syntax)
    {
        return CheckValue(BindExpression(syntax));
    }

    /* A value written in the body, read and converted implicitly to the type it is needed as. */
    internal BoundExpression BindConvertedValue(Statement syntax, SemanticType target)
    {
        ArgumentNullException.ThrowIfNull(target, nameof(target));
        return Convert(BindValue(syntax), target, syntax);
    }

    /* A parameter's default value, converted to the parameter's type, as C# checks one (§15.6.2, as Roslyn has
     * it): known at compile time, and converting by one of the language's implicit conversions. A string, or a
     * value boxed, would be converted when the code runs, so a parameter of a reference type other than string
     * takes neither, and a Nullable's default value wraps no value of a structure. Each mistake is reported at the
     * value, in that order. Null when there is one, or when the value has one of its own, which has been
     * reported. */
    internal BoundExpression? BindDefaultValue(FunctionParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter, nameof(parameter));
        Statement Syntax = parameter.DefaultValue
            ?? throw new ArgumentException($"The parameter \"{parameter}\" has no default value.", nameof(parameter));

        SemanticType Type = _body.ReadDeclaredType(parameter.Type);
        BoundExpression Value = BindValue(Syntax);
        if ((Type is ErrorType) || Value.HasErrors || (Value.Type is ErrorType))
        {
            return null;
        }

        string Name = parameter.SelfIdentifier.SourceCodeName;
        string Kind = MemberRelations.GetKindName(_body.Member);
        string MemberName = MemberRelations.GetDisplayName(_body.Member);
        if (!IsKnownWhenCompiled(Value))
        {
            _body.AddError(ErrorCreator.DefaultValueNotConstant.CreateOptions(Name, Kind, MemberName), Syntax);
            return null;
        }

        Conversion Implicit = _body.Context.Conversions.ClassifyImplicit(Value, Type);
        SemanticType? Underlying = _body.Context.Conversions.GetNullableUnderlying(Type);
        ErrorCreateOptions? Error = null;
        if (!Implicit.DoesExist || (Implicit.Kind == ConversionKind.ImplicitUserDefined))
        {
            Error = ErrorCreator.DefaultValueWithoutConversion.CreateOptions(Name, Kind, MemberName,
                DescribeOperandType(Value), Type.ToString());
        }
        else if ((Implicit.Kind == ConversionKind.Boxing) || ((Implicit.Kind == ConversionKind.ImplicitReference)
            && (Value.Type != null) && NumericTypes.IsLibraryType(Value.Type, LibraryTypes.String)))
        {
            Error = ErrorCreator.DefaultValueReferenceNotNull.CreateOptions(Name, Kind, MemberName, Type.ToString());
        }
        else if ((Implicit.Kind == ConversionKind.ImplicitNullable) && (Value.Type != null) && (Underlying != null)
            && (_body.Context.Conversions.GetNullableUnderlying(Value.Type) == null)
            && !FieldTypeChecker.IsConstantType(Underlying))
        {
            /* The value types a constant can have are C#'s simple types and enums. */
            Error = ErrorCreator.DefaultValueNullableNotSimple.CreateOptions(Name, Kind, MemberName,
                Value.Type.ToString());
        }

        if (Error is ErrorCreateOptions Found)
        {
            _body.AddError(Found, Syntax);
            return null;
        }
        return Convert(Value, Type, Syntax);
    }

    /* What is bound, as a value read: a type or a namespace is reported, as C# reports one where a value is
     * needed, and a property is read through its getter, which it has to have, and which has to be usable here. A
     * group of functions named without a call is bound by a later step. */
    internal BoundExpression CheckValue(BoundExpression bound)
    {
        ArgumentNullException.ThrowIfNull(bound, nameof(bound));

        switch (bound)
        {
            case BoundMethodGroup Group:
                return new BoundNotYetSupported(Group.Syntax!);

            case BoundTypeExpression TypeExpression:
                _body.AddError(ErrorCreator.TypeUsedAsValue.CreateOptions(TypeExpression.Type!.ToString(),
                    DescribeTypeKind(TypeExpression.Type)), bound.Syntax!);
                return new BoundBadExpression(bound.Syntax!, bound);

            case BoundNameSpaceExpression NameSpace:
                _body.AddError(ErrorCreator.NameSpaceUsedAsValue.CreateOptions(NameSpace.Name), bound.Syntax!);
                return new BoundBadExpression(bound.Syntax!, bound);

            case BoundPropertyAccess { Accessor: null } Property:
                return ReadProperty(Property);

            default:
                return bound;
        }
    }

    /* A value converted implicitly to the type it is needed as, as written where the syntax is, which is where a
     * conversion which does not exist is reported, as C# reports it: a constant which does not fit, a
     * conversion which needs a cast, null where it cannot be, and a user-defined conversion with no best
     * operator. The value is still given the type then, so that nothing using it reports the mistake again. A
     * value or a type which has errors is left as it is. */
    internal BoundExpression Convert(BoundExpression value, SemanticType target, Statement syntax)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(target, nameof(target));
        ArgumentNullException.ThrowIfNull(syntax, nameof(syntax));

        if ((value.Type is ErrorType) || (target is ErrorType) || value.HasErrors)
        {
            return value;
        }
        /* A throw gives no value, so it stands for one of any type; "?:" with no type of its own takes the one it is
         * converted to. */
        if (value is BoundThrowExpression)
        {
            return value;
        }
        if (value is BoundConditional { Type: null } Conditional)
        {
            return ConvertConditional(Conditional, target, syntax);
        }

        Conversion Implicit = _body.Context.Conversions.ClassifyImplicit(value, target);
        if (!Implicit.DoesExist)
        {
            ReportConversion(value, target, Implicit, syntax);
            return new BoundConversion(syntax, value, Implicit, target, false, null);
        }
        if (Implicit.Kind == ConversionKind.Identity)
        {
            return value;
        }
        if (Implicit.Kind == ConversionKind.DefaultLiteral)
        {
            return new BoundDefault(syntax, target, GetDefaultConstant(target));
        }

        ConstantValue? Constant = ConstantFolder.FoldImplicitConversion(value.ConstantValue, Implicit, target);
        return new BoundConversion(syntax, value, Implicit, target, false, Constant);
    }

    /* "base" before a '.': the object the member runs on, as its base class, whose members are reached without
     * overriding taking part. An interface has no base class, and neither has object. */
    internal BoundExpression BindBaseReceiver(BaseStatement syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax, nameof(syntax));

        if (_body.IsStatic || (_body.ContainingType == null))
        {
            _body.AddError(ErrorCreator.BaseInStaticCode.CreateOptions(MemberRelations.GetKindName(_body.Member),
                MemberRelations.GetDisplayName(_body.Member)), syntax);
            return new BoundBadExpression(syntax);
        }
        if (_body.IsInitializer)
        {
            _body.AddError(ErrorCreator.BaseInInitializer.CreateOptions(MemberRelations.GetKindName(_body.Member),
                MemberRelations.GetDisplayName(_body.Member)), syntax);
            return new BoundBadExpression(syntax);
        }

        DeclaredType? BaseClass = Resolution.Hierarchy.GetBaseClass(_body.ContainingType);
        if (BaseClass == null)
        {
            _body.AddError(ErrorCreator.BaseWithoutBaseClass.CreateOptions(MemberRelations.GetKindName(
                _body.ContainingType.Declaration), _body.ContainingType.ToString()), syntax);
            return new BoundBadExpression(syntax);
        }
        return new BoundBaseReference(syntax, BaseClass);
    }


    // Private methods.
    /* A literal's type is C#'s: a whole number's the first of int, uint, long and ulong which holds it, narrowed
     * by its suffix, and a number with a fraction or exponent a decimal, KGVL having no binary floating point. The
     * literal null has no type. */
    private BoundExpression BindLiteral(PrimitiveValueStatement literal)
    {
        switch (literal.Value)
        {
            case string Text:
                return new BoundLiteral(literal, _body.GetLibraryType(LibraryTypes.String),
                    ConstantValue.FromString(Text));

            case bool Truth:
                return new BoundLiteral(literal, _body.GetLibraryType(LibraryTypes.Boolean),
                    ConstantValue.FromBoolean(Truth));

            case IntegerNumber Number:
                return new BoundLiteral(literal, _body.GetLibraryType(GetIntegerLiteralType(Number)),
                    ConstantValue.FromInteger(Number.Value));

            case int Number:
                /* What the parser keeps for a number it could not read, which has been reported. */
                return new BoundLiteral(literal, _body.GetLibraryType(LibraryTypes.Int32),
                    ConstantValue.FromInteger(Number));

            case DecimalNumber Number:
                return new BoundLiteral(literal, _body.GetLibraryType(LibraryTypes.Decimal),
                    ConstantValue.FromDecimal(Number.Value));

            case CharConstant Character:
                return new BoundLiteral(literal, _body.GetLibraryType(LibraryTypes.Char),
                    ConstantValue.FromChar(Character.Value));

            case NullConstant:
                return new BoundLiteral(literal, null, ConstantValue.Null);

            default:
                throw new InvalidOperationException($"The parser made a literal of the unknown kind " +
                    $"\"{literal.Value.GetType()}\".");
        }
    }

    private LibraryType GetIntegerLiteralType(IntegerNumber number)
    {
        if (!number.IsUnsigned && !number.IsLong && (number.Value <= int.MaxValue))
        {
            return LibraryTypes.Int32;
        }
        if (!number.IsLong && (number.Value <= uint.MaxValue))
        {
            return LibraryTypes.UInt32;
        }
        if (!number.IsUnsigned && (number.Value <= long.MaxValue))
        {
            return LibraryTypes.Int64;
        }
        return LibraryTypes.UInt64;
    }

    /* "this", the object the member runs on, which a static member, what a namespace holds, and a starting value
     * have none of. */
    private BoundExpression BindThis(ThisStatement syntax)
    {
        if (_body.IsStatic || (_body.ContainingType == null))
        {
            _body.AddError(ErrorCreator.ThisInStaticCode.CreateOptions(MemberRelations.GetKindName(_body.Member),
                MemberRelations.GetDisplayName(_body.Member)), syntax);
            return new BoundBadExpression(syntax);
        }
        if (_body.IsInitializer)
        {
            _body.AddError(ErrorCreator.ThisInInitializer.CreateOptions(MemberRelations.GetKindName(_body.Member),
                MemberRelations.GetDisplayName(_body.Member)), syntax);
            return new BoundBadExpression(syntax);
        }
        return new BoundThisReference(syntax, _body.ContainingType, false);
    }

    /* "base" anywhere but before a '.', which is no value. */
    private BoundExpression BindBaseAlone(BaseStatement syntax)
    {
        _body.AddError(ErrorCreator.BaseWithoutMember.CreateOptions(), syntax);
        return new BoundBadExpression(syntax);
    }

    /* "default(T)" has the type named, which, as in C#, may be a static class, though not use one inside it;
     * "default" alone has none until it is converted to one. */
    private BoundExpression BindDefault(DefaultStatement syntax)
    {
        if (syntax.TargetType == null)
        {
            return new BoundDefault(syntax, null, null);
        }

        SemanticType Type = _body.ReadType(syntax.TargetType, syntax);
        if ((Type is ErrorType) || _body.CheckWrittenType(syntax.TargetType,
            MemberRelations.GetKindName(_body.Member), MemberRelations.GetDisplayName(_body.Member), syntax))
        {
            return new BoundBadExpression(syntax);
        }
        return new BoundDefault(syntax, Type, GetDefaultConstant(Type));
    }

    /* A type's default value is a constant for the types C# says: zero of a numeric type or an enum, false, the
     * char zero, and null of a reference type, a generic parameter known to be one included. */
    internal ConstantValue? GetDefaultConstant(SemanticType type)
    {
        ArgumentNullException.ThrowIfNull(type, nameof(type));

        LibraryType? Known = NumericTypes.GetLibraryType(type);
        if (Known == LibraryTypes.Decimal)
        {
            return ConstantValue.FromDecimal(TwoIntDecimal.Zero);
        }
        if (Known == LibraryTypes.Char)
        {
            return ConstantValue.FromChar(KGVL.CHAR_NONE);
        }
        if (NumericTypes.IsInteger(type) || (type is DeclaredType { Declaration: PackEnumeration }))
        {
            return ConstantValue.FromInteger(0);
        }
        if (Known == LibraryTypes.Boolean)
        {
            return ConstantValue.False;
        }
        return Resolution.Hierarchy.IsReferenceType(type) ? ConstantValue.Null : null;
    }

    /* Whether a default value is known when the code is compiled, as Roslyn decides it: a constant, or a "default",
     * cast or not, which a structure's default value is, though it is no constant. A cast of a constant which gives
     * no constant, as "(int?)5", is not, as in Roslyn. */
    private static bool IsKnownWhenCompiled(BoundExpression value)
    {
        if (value.ConstantValue != null)
        {
            return true;
        }

        BoundExpression Unconverted = value;
        while (Unconverted is BoundConversion Conversion)
        {
            Unconverted = Conversion.Operand;
        }
        return Unconverted is BoundDefault;
    }

    /* "(T)value", converted as C# casts it: by its implicit conversion when it has one, otherwise by an explicit
     * one, either of which may be user-defined. A cast which no conversion makes is reported as C# reports it,
     * and so is a constant cast to a numeric type or an enum it does not fit, since a constant out of its target's
     * range is an error, casts included, there being no "unchecked". */
    private BoundExpression BindCast(CastStatement syntax)
    {
        SemanticType Target = _body.ReadType(syntax.TargetCastType, syntax);
        bool IsTargetBad = (Target is ErrorType) || _body.CheckWrittenType(syntax.TargetCastType,
            MemberRelations.GetKindName(_body.Member), MemberRelations.GetDisplayName(_body.Member), syntax);
        if (!IsTargetBad && StaticClassUsageChecker.IsStaticClass(syntax.TargetCastType)
            && (syntax.TargetCastType.ArrayRank == 0))
        {
            _body.AddError(ErrorCreator.CastToStaticClass.CreateOptions(Target.ToString()), syntax);
            IsTargetBad = true;
        }
        BoundExpression Value = BindValue(syntax.StatementToCast);
        if (IsTargetBad || Value.HasErrors || (Value.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Value);
        }

        Conversion Implicit = _body.Context.Conversions.ClassifyImplicit(Value, Target);
        if (Implicit.Kind == ConversionKind.DefaultLiteral)
        {
            return new BoundDefault(syntax, Target, GetDefaultConstant(Target));
        }
        if (Implicit.DoesExist)
        {
            return new BoundConversion(syntax, Value, Implicit, Target, true, ConstantFolder.FoldImplicitConversion(
                Value.ConstantValue, Implicit, Target));
        }

        Conversion Explicit = _body.Context.Conversions.ClassifyExplicitOnly(Value, Target);
        if (!Explicit.DoesExist)
        {
            ReportCast(Value, Target, Explicit, syntax);
            return new BoundBadExpression(syntax, Value);
        }
        ConstantValue? Constant = ConstantFolder.FoldExplicitConversion(Value.ConstantValue, Explicit, Target,
            out bool IsOutOfRange);
        if (IsOutOfRange)
        {
            _body.AddError(ErrorCreator.ConstantDoesNotFit.CreateOptions(Value.ConstantValue!.ToString(),
                Target.ToString()), syntax);
            return new BoundBadExpression(syntax, Value);
        }
        return new BoundConversion(syntax, Value, Explicit, Target, true, Constant);
    }

    /* "value is T", a bool which is never a constant. As C# does, it warns when the types alone decide the answer,
     * and when T is a static class, which nothing is. */
    private BoundExpression BindIs(BinaryOperatorStatement syntax)
    {
        SemanticType? Target = BindTestedType((TypeOfStatement)syntax.Right, out bool IsStaticClass);
        BoundExpression Value = BindValue(syntax.Left);
        if ((Target == null) || Value.HasErrors || (Value.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Value);
        }

        if (IsStaticClass)
        {
            _body.AddWarning(ErrorCreator.TypeTestStaticClass.CreateOptions(Target.ToString()), syntax);
        }
        else if (GetTypeTestResult(Value, Target) is bool Result)
        {
            _body.AddWarning(Result ? ErrorCreator.TypeTestAlwaysTrue.CreateOptions(Target.ToString())
                : ErrorCreator.TypeTestNeverTrue.CreateOptions(Target.ToString()), syntax);
        }
        return new BoundIsOperator(syntax, Value, Target, _body.GetLibraryType(LibraryTypes.Boolean));
    }

    /* "value as T": the value when it is a T when the code runs, and null otherwise, as in C#. So T has to hold
     * null, and has to be reached from the value's type by a conversion which finds what the value is, or the two
     * have to involve a generic parameter, whose instantiations decide it. A conversion which could only make a
     * new value, between numeric types inside Nullables, always gives null, which C# warns about. */
    private BoundExpression BindAs(BinaryOperatorStatement syntax)
    {
        SemanticType? Target = BindTestedType((TypeOfStatement)syntax.Right, out bool IsStaticClass);
        BoundExpression Value = BindValue(syntax.Left);
        if ((Target == null) || Value.HasErrors || (Value.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Value);
        }

        if (IsStaticClass)
        {
            _body.AddWarning(ErrorCreator.TypeTestStaticClass.CreateOptions(Target.ToString()), syntax);
        }
        if ((Target is GenericParameterType) && !Resolution.Hierarchy.IsReferenceType(Target))
        {
            return Reject(Value, syntax, ErrorCreator.AsToUnconstrainedParameter.CreateOptions(Target.ToString()));
        }
        if (!Resolution.Hierarchy.IsReferenceType(Target)
            && (_body.Context.Conversions.GetNullableUnderlying(Target) == null))
        {
            return Reject(Value, syntax, ErrorCreator.AsToValueType.CreateOptions(Target.ToString()));
        }

        Conversion Found = (Value.Type == null) ? _body.Context.Conversions.ClassifyImplicit(Value, Target)
            : _body.Context.Conversions.ClassifyBuiltIn(Value.Type, Target);
        bool IsOpen = InvolvesGenericParameter(Target) || ((Value.Type != null)
            && InvolvesGenericParameter(Value.Type));
        if (!IsAsConversion(Found) && !IsOpen)
        {
            return Reject(Value, syntax, ErrorCreator.AsWithoutConversion.CreateOptions(
                Value.Type?.ToString() ?? string.Empty, Target.ToString()));
        }
        if ((Value.Type != null) && (Value.ConstantValue?.Kind == ConstantValueKind.Null))
        {
            _body.AddWarning(ErrorCreator.AsOfNull.CreateOptions(Target.ToString()), syntax);
        }
        else if (Found.Kind is ConversionKind.ImplicitNullable or ConversionKind.ExplicitNullable
            && (Found.Underlying?.Kind != ConversionKind.Identity))
        {
            _body.AddWarning(ErrorCreator.AsAlwaysNull.CreateOptions(Value.Type!.ToString(), Target.ToString()),
                syntax);
        }
        return new BoundAsOperator(syntax, Value, Found, Target);
    }

    /* The type "is" or "as" tests for, read and checked as any written type, or null when it has a mistake, which
     * has been reported. Whether it is a static class is the caller's to say, as C# warns rather than errs. */
    private SemanticType? BindTestedType(TypeOfStatement syntax, out bool isStaticClass)
    {
        isStaticClass = false;
        SemanticType Target = _body.ReadType(syntax.TargetType, syntax);
        if ((Target is ErrorType) || _body.CheckWrittenType(syntax.TargetType,
            MemberRelations.GetKindName(_body.Member), MemberRelations.GetDisplayName(_body.Member), syntax))
        {
            return null;
        }
        isStaticClass = StaticClassUsageChecker.IsStaticClass(syntax.TargetType)
            && (syntax.TargetType.ArrayRank == 0);
        return Target;
    }

    /* What "value is T" always gives when the types decide it, as Roslyn works it out for its warnings, or null
     * when only running the code can tell: false for null, for types no conversion joins, and through a numeric or
     * enum conversion, or a nullable one around a numeric conversion, which would make another value; true for a
     * value which cannot be null, of a type which is T, or wraps or boxes into it. */
    private bool? GetTypeTestResult(BoundExpression value, SemanticType target)
    {
        if (value.ConstantValue?.Kind == ConstantValueKind.Null)
        {
            return false;
        }
        if (value.Type == null)
        {
            return null;
        }

        bool IsNeverNull = Resolution.Hierarchy.IsValueType(value.Type)
            && (_body.Context.Conversions.GetNullableUnderlying(value.Type) == null);
        Conversion Found = _body.Context.Conversions.ClassifyBuiltIn(value.Type, target);
        switch (Found.Kind)
        {
            case ConversionKind.None:
                return (InvolvesGenericParameter(value.Type) || InvolvesGenericParameter(target)) ? null : false;

            case ConversionKind.ImplicitNumeric:
            case ConversionKind.ExplicitNumeric:
            case ConversionKind.ImplicitEnumeration:
            case ConversionKind.ExplicitEnumeration:
                return false;

            case ConversionKind.Identity:
            case ConversionKind.ImplicitReference:
            case ConversionKind.Boxing:
                return IsNeverNull ? true : null;

            case ConversionKind.ImplicitNullable:
                return (Found.Underlying?.Kind != ConversionKind.Identity) ? false : (IsNeverNull ? true : null);

            case ConversionKind.ExplicitNullable:
                return (Found.Underlying?.Kind != ConversionKind.Identity) ? false : null;

            default:
                return null;
        }
    }

    /* The conversions by which "as" finds what a value is, as C# lists them. */
    private static bool IsAsConversion(Conversion conversion)
    {
        return conversion.Kind is ConversionKind.Identity or ConversionKind.ImplicitNullable
            or ConversionKind.ExplicitNullable or ConversionKind.ImplicitReference or ConversionKind.ExplicitReference
            or ConversionKind.Boxing or ConversionKind.Unboxing or ConversionKind.NullLiteral;
    }

    /* Whether a type is a generic parameter, or is made with one, as a type argument or around it. */
    private static bool InvolvesGenericParameter(SemanticType type)
    {
        return (type is GenericParameterType) || ((type is DeclaredType Declared)
            && (Declared.TypeArguments.Any(argument => InvolvesGenericParameter(argument))
                || ((Declared.ContainingType != null) && InvolvesGenericParameter(Declared.ContainingType))));
    }

    /* An operator on one value, "-x", "+x", "!x" or "~x", which C# finds as it finds any (OperatorResolver), its
     * operand converted to what it takes; a constant when C# says it is one, an integer one which overflows being
     * an error. As in C#, a minus written straight before the literal 2147483648, or 9223372036854775808, makes
     * int's or long's smallest value, which that literal alone is too large to be. */
    private BoundExpression BindUnary(UnaryOperatorStatement syntax)
    {
        if (GetNegatedLimit(syntax) is BoundExpression Limit)
        {
            return Limit;
        }
        BoundExpression Operand = BindValue(syntax.Operand);
        if (Operand.HasErrors || (Operand.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Operand);
        }

        /* As in C#, a unary operator gives "default" written alone no type, and the literal null has none to find
         * the operator by. */
        OverloadableOperator Kind = GetOverloadableOperator(syntax.Operator)!.Value;
        string Spelling = SignatureFormatter.GetOperatorSpelling(Kind);
        if (IsDefaultLiteral(Operand))
        {
            return Reject(Operand, syntax, ErrorCreator.DefaultWithoutType.CreateOptions());
        }
        if (IsNullLiteral(Operand))
        {
            return Reject(Operand, syntax, ErrorCreator.OperatorOnTypelessValue.CreateOptions(Spelling,
                KGVL.KEYWORD_NULL));
        }

        OverloadResult<OperatorCandidate> Result = _body.Context.Operators.ResolveUnary(Kind, Operand);
        if (Result.Best == null)
        {
            return Reject(Operand, syntax, Result.IsAmbiguous
                ? ErrorCreator.UnaryOperatorAmbiguous.CreateOptions(Spelling, DescribeOperandType(Operand),
                    DescribeCandidate(Result.Applicable[0]), DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.UnaryOperatorNotApplicable.CreateOptions(Spelling, DescribeOperandType(Operand)));
        }

        OperatorCandidate Chosen = Result.Best;
        BoundExpression Converted = Convert(Operand, Chosen.ParameterTypes[0], syntax.Operand);
        ConstantValue? Constant = ConstantFolder.FoldOperator(Chosen, new[] { Converted.ConstantValue },
            out ConstantFoldError Error);
        if (Error != ConstantFoldError.None)
        {
            return RejectConstant(Error, Chosen.ReturnType, syntax, Converted);
        }
        if (Chosen.IsLifted && IsNeverValued(Converted))
        {
            _body.AddWarning(ErrorCreator.LiftedOperatorAlwaysNull.CreateOptions(Chosen.ReturnType.ToString()),
                syntax);
        }
        return new BoundUnaryOperator(syntax, syntax.Operator, Converted, Chosen.Source, Chosen.Method,
            Chosen.IsLifted, Chosen.ReturnType, Constant);
    }

    /* "-2147483648" and "-9223372036854775808", as C# reads them, or null for anything else. */
    private BoundExpression? GetNegatedLimit(UnaryOperatorStatement syntax)
    {
        if ((syntax.Operator != StatementOperator.Negation)
            || (syntax.Operand is not PrimitiveValueStatement { IsParenthesized: false, Value: IntegerNumber Number })
            || Number.HasUnsignedSuffix)
        {
            return null;
        }
        if (!Number.HasLongSuffix && (Number.Value == ((ulong)int.MaxValue + 1)))
        {
            return new BoundLiteral(syntax, _body.GetLibraryType(LibraryTypes.Int32),
                ConstantValue.FromInteger(int.MinValue));
        }
        if (Number.Value == ((ulong)long.MaxValue + 1))
        {
            return new BoundLiteral(syntax, _body.GetLibraryType(LibraryTypes.Int64),
                ConstantValue.FromInteger(long.MinValue));
        }
        return null;
    }

    /* An operator between two values, which C# finds as it finds any (OperatorResolver), the operands converted to
     * what it takes; a constant when C# says it is one, an integer one which overflows or divides by zero being an
     * error, and a decimal one worked out as the runtime works it out. C#'s warnings about comparisons which can
     * tell nothing are given too. */
    private BoundExpression BindBinary(BinaryOperatorStatement syntax)
    {
        BoundExpression Left = BindValue(syntax.Left);
        BoundExpression Right = BindValue(syntax.Right);
        if (Left.HasErrors || Right.HasErrors || (Left.Type is ErrorType) || (Right.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Left, Right);
        }

        /* As in C#, "default" written alone takes the other operand's type in "==" and "!=", and no other operator
         * gives it one. */
        OverloadableOperator Kind = GetOverloadableOperator(syntax.Operator)!.Value;
        string Spelling = SignatureFormatter.GetOperatorSpelling(Kind);
        bool IsEquality = Kind is OverloadableOperator.Equals or OverloadableOperator.NotEquals;
        if (IsEquality && IsNullLiteral(Left) && IsNullLiteral(Right))
        {
            return BindNullEquality(syntax, Kind, Left, Right);
        }
        if (!IsEquality && (IsDefaultLiteral(Left) || IsDefaultLiteral(Right)))
        {
            _body.AddError(ErrorCreator.OperatorOnTypelessValue.CreateOptions(Spelling, KGVL.KEYWORD_DEFAULT),
                syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        OverloadResult<OperatorCandidate> Result = _body.Context.Operators.ResolveBinary(Kind, Left, Right);
        if (Result.Best == null)
        {
            _body.AddError(Result.IsAmbiguous
                ? ErrorCreator.BinaryOperatorAmbiguous.CreateOptions(Spelling, DescribeOperandType(Left),
                    DescribeOperandType(Right), DescribeCandidate(Result.Applicable[0]),
                    DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.BinaryOperatorNotApplicable.CreateOptions(Spelling, DescribeOperandType(Left),
                    DescribeOperandType(Right)), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        OperatorCandidate Chosen = Result.Best;
        BoundExpression ConvertedLeft = Convert(Left, Chosen.ParameterTypes[0], syntax.Left);
        BoundExpression ConvertedRight = Convert(Right, Chosen.ParameterTypes[1], syntax.Right);
        ConstantValue? Constant = ConstantFolder.FoldOperator(Chosen, new[] { ConvertedLeft.ConstantValue,
            ConvertedRight.ConstantValue }, out ConstantFoldError Error);
        if (Error != ConstantFoldError.None)
        {
            return RejectConstant(Error, Chosen.ReturnType, syntax, ConvertedLeft, ConvertedRight);
        }
        WarnAboutComparison(syntax, Chosen, Left, Right);
        WarnAboutLiftedNull(syntax, Chosen, ConvertedLeft, ConvertedRight);
        return new BoundBinaryOperator(syntax, syntax.Operator, ConvertedLeft, ConvertedRight, Chosen.Source,
            Chosen.Method, Chosen.IsLifted, Chosen.ReturnType, Constant);
    }

    /* "null == null" and "null != null": constants, which C# works out without looking for an operator, two nulls
     * being the same reference. */
    private BoundExpression BindNullEquality(BinaryOperatorStatement syntax, OverloadableOperator kind,
        BoundExpression left, BoundExpression right)
    {
        SemanticType Object = _body.GetLibraryType(LibraryTypes.Object);
        return new BoundBinaryOperator(syntax, syntax.Operator, Convert(left, Object, syntax.Left),
            Convert(right, Object, syntax.Right), OperatorSource.ReferenceEquality, null, false,
            _body.GetLibraryType(LibraryTypes.Boolean),
            ConstantValue.FromBoolean(kind == OverloadableOperator.Equals));
    }

    /* "left && right" and "left || right", on bools only, as KGVL has no "operator true", the
     * right operand run only when the left one does not decide; a constant when both operands are. */
    private BoundExpression BindLogical(BinaryOperatorStatement syntax)
    {
        BoundExpression Left = BindValue(syntax.Left);
        BoundExpression Right = BindValue(syntax.Right);
        if (Left.HasErrors || Right.HasErrors || (Left.Type is ErrorType) || (Right.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Left, Right);
        }
        if (IsDefaultLiteral(Left) || IsDefaultLiteral(Right))
        {
            _body.AddError(ErrorCreator.DefaultWithoutType.CreateOptions(), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        SemanticType Boolean = _body.GetLibraryType(LibraryTypes.Boolean);
        if (!_body.Context.Conversions.ClassifyImplicit(Left, Boolean).DoesExist
            || !_body.Context.Conversions.ClassifyImplicit(Right, Boolean).DoesExist)
        {
            string Spelling = (syntax.Operator == StatementOperator.ConditionalAnd) ? KGVL.OPERATOR_CONDITIONAL_AND
                : KGVL.OPERATOR_CONDITIONAL_OR;
            _body.AddError(ErrorCreator.BinaryOperatorNotApplicable.CreateOptions(Spelling,
                DescribeOperandType(Left), DescribeOperandType(Right)), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        BoundExpression ConvertedLeft = Convert(Left, Boolean, syntax.Left);
        BoundExpression ConvertedRight = Convert(Right, Boolean, syntax.Right);
        ConstantValue? Constant = null;
        if ((ConvertedLeft.ConstantValue?.Kind == ConstantValueKind.Boolean)
            && (ConvertedRight.ConstantValue?.Kind == ConstantValueKind.Boolean))
        {
            bool First = ConvertedLeft.ConstantValue.Boolean;
            bool Second = ConvertedRight.ConstantValue.Boolean;
            Constant = ConstantValue.FromBoolean((syntax.Operator == StatementOperator.ConditionalAnd)
                ? (First && Second) : (First || Second));
        }
        return new BoundBinaryOperator(syntax, syntax.Operator, ConvertedLeft, ConvertedRight,
            OperatorSource.Logical, null, false, Boolean, Constant);
    }

    /* C#'s warnings about comparisons which can tell nothing: something compared with itself (CS1718), an integer
     * compared with a constant its type cannot hold (CS0652), and references compared where one's type has an
     * equality of its own, which is not the one used (CS0252 and CS0253). The operands are as written, before their
     * conversions. A value which is never null compared with null is WarnAboutLiftedNull's. */
    private void WarnAboutComparison(BinaryOperatorStatement syntax, OperatorCandidate chosen, BoundExpression left,
        BoundExpression right)
    {
        if (!OperatorResolver.IsComparison(chosen.Operator))
        {
            return;
        }

        if (GetSameVariableName(left, right) is string Name)
        {
            _body.AddWarning(ErrorCreator.ComparisonWithItself.CreateOptions(Name), syntax);
        }
        else if ((chosen.Source == OperatorSource.Declared) && !chosen.IsLifted
            && (GetConstantOutsideType(left, right) ?? GetConstantOutsideType(right, left)) is (string, SemanticType)
                Outside)
        {
            _body.AddWarning(ErrorCreator.ComparisonOutsideRange.CreateOptions(Outside.Item1,
                Outside.Item2.ToString()), syntax);
        }
        else if ((chosen.Source == OperatorSource.ReferenceEquality) && (left.Type != null) && (right.Type != null))
        {
            WarnAboutReferenceComparison(syntax, chosen.Operator, left.Type, right.Type);
        }
    }

    /* C#'s warnings about an operator on Nullables given a value which never has one, as Roslyn gives them, on the
     * operands as converted to what the operator takes: comparing the order is always false (CS0464), comparing
     * for equality with a value which always has one is always false, or true for "!=" (CS0472, and CS8073 for a
     * user-defined operator), and anything else always gives null (CS0458), but "&" and "|" between bools, which
     * can give a value with null on one side. */
    private void WarnAboutLiftedNull(BinaryOperatorStatement syntax, OperatorCandidate chosen, BoundExpression left,
        BoundExpression right)
    {
        if (!chosen.IsLifted && (chosen.Source != OperatorSource.NullableEquality))
        {
            return;
        }

        switch (chosen.Operator)
        {
            case OverloadableOperator.LessThan or OverloadableOperator.LargerThan
                or OverloadableOperator.LessThanOrEqual or OverloadableOperator.LargerOrEqual:
                BoundExpression? NeverValued = IsNeverValued(right) ? right : (IsNeverValued(left) ? left : null);
                if ((NeverValued != null) && (GetNullableWarningType(NeverValued) is SemanticType NullType))
                {
                    _body.AddWarning(ErrorCreator.LiftedComparisonWithNull.CreateOptions(NullType.ToString()),
                        syntax);
                }
                break;

            case OverloadableOperator.Equals or OverloadableOperator.NotEquals:
                BoundExpression? Valued = (IsNeverValued(left) && IsAlwaysValued(right)) ? right
                    : ((IsAlwaysValued(left) && IsNeverValued(right)) ? left : null);
                if (Valued != null)
                {
                    string Result = (chosen.Operator == OverloadableOperator.NotEquals) ? KGVL.KEYWORD_TRUE
                        : KGVL.KEYWORD_FALSE;
                    _body.AddWarning(ErrorCreator.ValueComparedWithNull.CreateOptions(
                        GetValuedType(Valued).ToString(), Result), syntax);
                }
                break;

            case OverloadableOperator.BitwiseAnd or OverloadableOperator.BitwiseOr:
                if ((IsNeverValued(left) && IsNonBooleanNullable(right))
                    || (IsNeverValued(right) && IsNonBooleanNullable(left)))
                {
                    _body.AddWarning(ErrorCreator.LiftedOperatorAlwaysNull.CreateOptions(
                        chosen.ReturnType.ToString()), syntax);
                }
                break;

            default:
                if (IsNeverValued(left) || IsNeverValued(right))
                {
                    _body.AddWarning(ErrorCreator.LiftedOperatorAlwaysNull.CreateOptions(
                        chosen.ReturnType.ToString()), syntax);
                }
                break;
        }
    }

    /* Whether a value given to an operator on Nullables never has one, as Roslyn tells it for its warnings: the
     * literal null, a Nullable's default, or either converted to a Nullable. */
    private bool IsNeverValued(BoundExpression value)
    {
        if (IsNullLiteral(value))
        {
            return true;
        }
        if ((value.Type == null) || (_body.Context.Conversions.GetNullableUnderlying(value.Type) == null))
        {
            return false;
        }
        return value switch
        {
            BoundDefault => true,
            BoundConversion { Conversion.Kind: ConversionKind.NullLiteral } => true,
            BoundConversion { Conversion.Kind: ConversionKind.ImplicitNullable or ConversionKind.ExplicitNullable }
                Converted => IsNeverValued(Converted.Operand),
            _ => false
        };
    }

    /* Whether a value given to an operator on Nullables always has one: one of a type which is not a Nullable, or
     * one converted to a Nullable from such a value. */
    private bool IsAlwaysValued(BoundExpression value)
    {
        if (value.Type == null)
        {
            return false;
        }
        if (_body.Context.Conversions.GetNullableUnderlying(value.Type) == null)
        {
            return true;
        }
        return (value is BoundConversion { Conversion.Kind: ConversionKind.ImplicitNullable
            or ConversionKind.ExplicitNullable } Converted) && IsAlwaysValued(Converted.Operand);
    }

    /* The type of the value which always has one, as the warning names it: what was converted to a Nullable. */
    private static SemanticType GetValuedType(BoundExpression value)
    {
        BoundExpression Unconverted = value;
        while (Unconverted is BoundConversion { Conversion.Kind: ConversionKind.ImplicitNullable
            or ConversionKind.ExplicitNullable } Converted)
        {
            Unconverted = Converted.Operand;
        }
        return Unconverted.Type!;
    }

    /* The Nullable type a warning about a value which never has one names, as Roslyn names it: past the conversions
     * from one Nullable to another, the first. Null for a value which is not a Nullable. */
    private SemanticType? GetNullableWarningType(BoundExpression value)
    {
        if ((value.Type == null) || (_body.Context.Conversions.GetNullableUnderlying(value.Type) == null))
        {
            return null;
        }
        if ((value is BoundConversion { Conversion.Kind: ConversionKind.ImplicitNullable
            or ConversionKind.ExplicitNullable } Converted) && (GetNullableWarningType(Converted.Operand) is
                SemanticType Inner))
        {
            return Inner;
        }
        return value.Type;
    }

    private bool IsNonBooleanNullable(BoundExpression value)
    {
        SemanticType? Underlying = (value.Type == null) ? null
            : _body.Context.Conversions.GetNullableUnderlying(value.Type);
        return (Underlying != null) && !NumericTypes.IsLibraryType(Underlying, LibraryTypes.Boolean);
    }

    /* The name of what both operands name, when they are the same local, parameter, or field of the same object,
     * as Roslyn tells it; null otherwise. */
    private static string? GetSameVariableName(BoundExpression left, BoundExpression right)
    {
        return (left, right) switch
        {
            (BoundLocal First, BoundLocal Second) when ReferenceEquals(First.Local, Second.Local) => First.Local.Name,
            (BoundParameter First, BoundParameter Second) when ReferenceEquals(First.Parameter, Second.Parameter)
                => First.Parameter.SelfIdentifier.SourceCodeName,
            (BoundFieldAccess First, BoundFieldAccess Second) when ReferenceEquals(First.Field, Second.Field)
                && (((First.Receiver == null) && (Second.Receiver == null))
                    || ((First.Receiver is BoundThisReference) && (Second.Receiver is BoundThisReference)))
                => First.Field.SelfIdentifier.SourceCodeName,
            _ => null
        };
    }

    /* A constant integer compared with a value of an integer type or char which cannot hold it, with that type. */
    private (string, SemanticType)? GetConstantOutsideType(BoundExpression constant, BoundExpression value)
    {
        if ((constant.ConstantValue?.Kind != ConstantValueKind.Integer) || (value.ConstantValue != null)
            || (value.Type == null))
        {
            return null;
        }
        LibraryType? Type = NumericTypes.GetLibraryType(value.Type);
        bool IsIntegral = (Type != null) && (LibraryTypes.Integers.Contains(Type) || (Type == LibraryTypes.Char));
        if (!IsIntegral || NumericTypes.IsInRange(constant.ConstantValue.Integer, Type!))
        {
            return null;
        }
        return (constant.ConstantValue.ToString(), value.Type);
    }

    /* References compared where exactly one side's type has its own equality operator, which goes unused, since
     * the other side is not of that type; the warning says which side to cast, as C#'s does. */
    private void WarnAboutReferenceComparison(BinaryOperatorStatement syntax, OverloadableOperator kind,
        SemanticType left, SemanticType right)
    {
        bool IsLeftOwn = HasOwnOperator(left, kind);
        bool IsRightOwn = HasOwnOperator(right, kind);
        string Spelling = SignatureFormatter.GetOperatorSpelling(kind);
        if (IsLeftOwn && !IsRightOwn)
        {
            _body.AddWarning(ErrorCreator.ReferenceComparisonCastRight.CreateOptions(left.ToString(), Spelling),
                syntax);
        }
        else if (IsRightOwn && !IsLeftOwn)
        {
            _body.AddWarning(ErrorCreator.ReferenceComparisonCastLeft.CreateOptions(right.ToString(), Spelling),
                syntax);
        }
    }

    private static bool HasOwnOperator(SemanticType type, OverloadableOperator kind)
    {
        return (type is DeclaredType { Declaration: IOperatorOverloadHolder Holder })
            && Holder.OperatorOverloads[kind].Any();
    }

    private static bool IsNullLiteral(BoundExpression value)
    {
        return (value.Type == null) && (value.ConstantValue?.Kind == ConstantValueKind.Null);
    }

    /* "default" written alone, which takes its type from where it is used. */
    private static bool IsDefaultLiteral(BoundExpression value)
    {
        return value is BoundDefault { Type: null };
    }

    /* An operand's type as messages name it, or what it is when it has none. */
    private static string DescribeOperandType(BoundExpression operand)
    {
        return operand.Type?.ToString()
            ?? ((operand.ConstantValue?.Kind == ConstantValueKind.Null) ? KGVL.KEYWORD_NULL : KGVL.KEYWORD_DEFAULT);
    }

    /* An operator overload resolution could choose, as messages name it, with what it takes. */
    private static string DescribeCandidate(OperatorCandidate candidate)
    {
        string Parameters = KGVL.OPEN_PARENTHESIS + string.Join(KGVL.COMMA + " ",
            candidate.ParameterTypes.Select(type => type.ToString())) + KGVL.CLOSE_PARENTHESIS;
        return (candidate.Method != null) ? MemberRelations.GetQualifiedDisplayName(candidate.Method) + Parameters
            : KGVL.KEYWORD_OPERATOR + " " + SignatureFormatter.GetOperatorSpelling(candidate.Operator) + Parameters;
    }

    /* Reports a constant which could not be worked out: an integer one which overflows its type, or which divides
     * by zero. */
    private BoundExpression RejectConstant(ConstantFoldError error, SemanticType resultType, Statement syntax,
        params BoundExpression[] operands)
    {
        _body.AddError((error == ConstantFoldError.Overflow)
            ? ErrorCreator.ConstantOverflow.CreateOptions(resultType.ToString())
            : ErrorCreator.ConstantDivisionByZero.CreateOptions(), syntax);
        return new BoundBadExpression(syntax, operands);
    }

    /* The operator a written one runs as, or null for one which no type can declare: "&&", "||", "??", "?.", "is"
     * and "as", and the event ones. */
    private static OverloadableOperator? GetOverloadableOperator(StatementOperator written)
    {
        return written switch
        {
            StatementOperator.Addition => OverloadableOperator.Addition,
            StatementOperator.Subtraction => OverloadableOperator.Subtraction,
            StatementOperator.Multiplication => OverloadableOperator.Multiplication,
            StatementOperator.Division => OverloadableOperator.Division,
            StatementOperator.Modulo => OverloadableOperator.Modulo,
            StatementOperator.Negation => OverloadableOperator.Negation,
            StatementOperator.UnaryPlus => OverloadableOperator.UnaryPlus,
            StatementOperator.Not => OverloadableOperator.LogicalNot,
            StatementOperator.BitwiseComplement => OverloadableOperator.BitwiseComplement,
            StatementOperator.Increment => OverloadableOperator.Increment,
            StatementOperator.Decrement => OverloadableOperator.Decrement,
            StatementOperator.Equals => OverloadableOperator.Equals,
            StatementOperator.NotEquals => OverloadableOperator.NotEquals,
            StatementOperator.LargerThan => OverloadableOperator.LargerThan,
            StatementOperator.LessThan => OverloadableOperator.LessThan,
            StatementOperator.LargerOrEqual => OverloadableOperator.LargerOrEqual,
            StatementOperator.LessThanOrEqual => OverloadableOperator.LessThanOrEqual,
            StatementOperator.LeftShift => OverloadableOperator.LeftShift,
            StatementOperator.RightShift => OverloadableOperator.RightShift,
            StatementOperator.UnsignedRightShift => OverloadableOperator.UnsignedRightShift,
            StatementOperator.BitwiseAnd => OverloadableOperator.BitwiseAnd,
            StatementOperator.BitwiseOr => OverloadableOperator.BitwiseOr,
            StatementOperator.BitwiseXor => OverloadableOperator.BitwiseXor,
            _ => null
        };
    }

    /* "target op= value", as C# binds it (§12.21.4): the operator found for "target op value", whose result is given
     * back to the target. A predefined operator's result (a builtin one's, an enum's, or string's) may be converted
     * back explicitly, as "b += 1" for a byte does, when the value converts to the target's type implicitly, or the
     * operator is a shift; any other's has to convert implicitly. "default" alone has no type for the operator to
     * take, as in C#. */
    private BoundExpression BindCompoundAssignment(AssignmentStatement syntax)
    {
        (BoundExpression Written, BoundExpression Read)? Target = BindReadWriteTarget(syntax.Target,
            ErrorCreator.NotAssignable.CreateOptions());
        BoundExpression Value = BindValue(syntax.Value);
        if ((Target == null) || Value.HasErrors || (Value.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Value);
        }

        (BoundExpression Written, BoundExpression Read) = Target.Value;
        OverloadableOperator Kind = GetCompoundOperator(syntax.Operator);
        string Spelling = SignatureFormatter.GetOperatorSpelling(Kind) + KGVL.ASSIGN;
        if (IsDefaultLiteral(Value))
        {
            _body.AddError(ErrorCreator.OperatorOnTypelessValue.CreateOptions(Spelling, KGVL.KEYWORD_DEFAULT),
                syntax);
            return new BoundBadExpression(syntax, Written, Value);
        }

        OverloadResult<OperatorCandidate> Result = _body.Context.Operators.ResolveBinary(Kind, Read, Value);
        if (Result.Best == null)
        {
            _body.AddError(Result.IsAmbiguous
                ? ErrorCreator.BinaryOperatorAmbiguous.CreateOptions(Spelling, DescribeOperandType(Read),
                    DescribeOperandType(Value), DescribeCandidate(Result.Applicable[0]),
                    DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.BinaryOperatorNotApplicable.CreateOptions(Spelling, DescribeOperandType(Read),
                    DescribeOperandType(Value)), syntax);
            return new BoundBadExpression(syntax, Written, Value);
        }

        OperatorCandidate Chosen = Result.Best;
        SemanticType TargetType = Written.Type!;
        BoundExpression Converted = Convert(Value, Chosen.ParameterTypes[1], syntax.Value);
        BoundExpression OperatorResult = new BoundDefault(syntax, Chosen.ReturnType, null);
        Conversion ResultImplicit = _body.Context.Conversions.ClassifyImplicit(OperatorResult, TargetType);
        bool IsPredefined = (Chosen.Source == OperatorSource.Enumeration)
            || ((Chosen.Method != null) && OperatorResolver.IsPredefined(Chosen.Method, Resolution.Registry));
        bool IsValueFitting = (Kind is OverloadableOperator.LeftShift or OverloadableOperator.RightShift
            or OverloadableOperator.UnsignedRightShift)
            || _body.Context.Conversions.ClassifyImplicit(Value, TargetType).DoesExist;
        Conversion ResultConversion = ResultImplicit;
        if (!ResultImplicit.DoesExist && IsPredefined && IsValueFitting)
        {
            ResultConversion = _body.Context.Conversions.ClassifyExplicitOnly(OperatorResult, TargetType);
        }
        if (!ResultConversion.DoesExist)
        {
            bool IsUnfittingConstant = IsPredefined && (Value.ConstantValue != null) && (Value.Type != null)
                && _body.Context.Conversions.IsConstantConvertible(Value.Type, TargetType);
            if (IsUnfittingConstant)
            {
                _body.AddError(ErrorCreator.ConstantDoesNotFit.CreateOptions(Value.ConstantValue!.ToString(),
                    TargetType.ToString()), syntax);
            }
            else
            {
                ReportConversion(OperatorResult, TargetType, ResultImplicit, syntax);
            }
            return new BoundBadExpression(syntax, Written, Converted);
        }

        if (Chosen.IsLifted && IsNeverValued(Converted))
        {
            _body.AddWarning(ErrorCreator.LiftedOperatorAlwaysNull.CreateOptions(TargetType.ToString()), syntax);
        }
        Conversion LeftConversion = _body.Context.Conversions.ClassifyImplicit(Read, Chosen.ParameterTypes[0]);
        return new BoundCompoundAssignment(syntax, Written, Converted, Kind, Chosen.Source, Chosen.Method,
            Chosen.IsLifted, LeftConversion, ResultConversion, TargetType);
    }

    /* "++" or "--" before or after what can be given a value and read, through the operator C# finds for it:
     * a builtin one of the library's, one an enum has, or a user-defined one, whose result has to convert back to
     * the target's type. */
    private BoundExpression BindIncrement(UnaryOperatorStatement syntax)
    {
        (BoundExpression Written, BoundExpression Read)? Target = BindReadWriteTarget(syntax.Operand,
            ErrorCreator.IncrementOperandNotVariable.CreateOptions());
        if (Target == null)
        {
            return new BoundBadExpression(syntax);
        }

        (BoundExpression Written, BoundExpression Read) = Target.Value;
        bool IsIncrement = syntax.Operator == StatementOperator.Increment;
        OverloadableOperator Kind = IsIncrement ? OverloadableOperator.Increment : OverloadableOperator.Decrement;
        OverloadResult<OperatorCandidate> Result = _body.Context.Operators.ResolveUnary(Kind, Read);
        if (Result.Best == null)
        {
            string Spelling = SignatureFormatter.GetOperatorSpelling(Kind);
            return Reject(Written, syntax, Result.IsAmbiguous
                ? ErrorCreator.UnaryOperatorAmbiguous.CreateOptions(Spelling, DescribeOperandType(Read),
                    DescribeCandidate(Result.Applicable[0]), DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.UnaryOperatorNotApplicable.CreateOptions(Spelling, DescribeOperandType(Read)));
        }

        OperatorCandidate Chosen = Result.Best;
        BoundExpression OperatorResult = new BoundDefault(syntax, Chosen.ReturnType, null);
        Conversion Back = _body.Context.Conversions.ClassifyImplicit(OperatorResult, Written.Type!);
        if (!Back.DoesExist)
        {
            ReportConversion(OperatorResult, Written.Type!, Back, syntax);
            return new BoundBadExpression(syntax, Written);
        }
        return new BoundIncrementOperator(syntax, Written, IsIncrement, syntax.IsPrefix, Chosen.Source, Chosen.Method,
            Chosen.IsLifted, Written.Type!);
    }

    /* "condition ? whenTrue : whenFalse", the condition converted to bool. Its type is the one of the two values'
     * types the other converts to implicitly, and not back, as C# picks it (§12.18); with none, it has no type of
     * its own, and takes the one it is converted to, as C# allows since version 9. A constant when all three are. */
    private BoundExpression BindConditional(TernaryStatement syntax)
    {
        BoundExpression Condition = BindConvertedValue(syntax.Condition, _body.GetLibraryType(LibraryTypes.Boolean));
        BoundExpression WhenTrue = BindValue(syntax.IfBody[0]);
        BoundExpression WhenFalse = BindValue(syntax.ElseBody![0]);
        if (Condition.HasErrors || WhenTrue.HasErrors || WhenFalse.HasErrors || (WhenTrue.Type is ErrorType)
            || (WhenFalse.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Condition, WhenTrue, WhenFalse);
        }

        SemanticType? Type = GetConditionalType(WhenTrue, WhenFalse, syntax);
        if (Type == null)
        {
            return new BoundConditional(syntax, Condition, WhenTrue, WhenFalse, null, null);
        }
        return MakeConditional(syntax, Condition, Convert(WhenTrue, Type, syntax.IfBody[0]),
            Convert(WhenFalse, Type, syntax.ElseBody[0]), Type);
    }

    /* The type of "?:", as C# finds it: of two types, the one the other converts to implicitly, and not back; of a
     * type and a value with none, null, "default" or a throw, the type, when the value converts to it. */
    private SemanticType? GetConditionalType(BoundExpression whenTrue, BoundExpression whenFalse, Statement syntax)
    {
        SemanticType? First = whenTrue.Type;
        SemanticType? Second = whenFalse.Type;
        if ((First != null) && (Second != null))
        {
            if (First.Equals(Second))
            {
                return First;
            }
            bool IsFirstToSecond = _body.Context.Conversions.ClassifyImplicit(new BoundDefault(syntax, First, null),
                Second).DoesExist;
            bool IsSecondToFirst = _body.Context.Conversions.ClassifyImplicit(new BoundDefault(syntax, Second, null),
                First).DoesExist;
            return (IsFirstToSecond == IsSecondToFirst) ? null : (IsFirstToSecond ? Second : First);
        }
        if (First != null)
        {
            return IsConvertibleWithoutType(whenFalse, First) ? First : null;
        }
        if (Second != null)
        {
            return IsConvertibleWithoutType(whenTrue, Second) ? Second : null;
        }
        return null;
    }

    private bool IsConvertibleWithoutType(BoundExpression value, SemanticType target)
    {
        return (value is BoundThrowExpression) || _body.Context.Conversions.ClassifyImplicit(value, target).DoesExist;
    }

    /* "?:" of the type given, its values converted to it; a constant when all three are. */
    private BoundExpression MakeConditional(TernaryStatement syntax, BoundExpression condition,
        BoundExpression whenTrue, BoundExpression whenFalse, SemanticType type)
    {
        ConstantValue? Constant = null;
        if ((condition.ConstantValue?.Kind == ConstantValueKind.Boolean) && (whenTrue.ConstantValue != null)
            && (whenFalse.ConstantValue != null))
        {
            Constant = condition.ConstantValue.Boolean ? whenTrue.ConstantValue : whenFalse.ConstantValue;
        }
        return new BoundConditional(syntax, condition, whenTrue, whenFalse, type, Constant);
    }

    /* "?:" with no type of its own, given the type it is converted to, as C# allows since version 9: each value
     * converted to it, or reported as C# reports it, when either cannot be. */
    private BoundExpression ConvertConditional(BoundConditional conditional, SemanticType target, Statement syntax)
    {
        TernaryStatement Ternary = (TernaryStatement)conditional.Syntax!;
        if (!IsConvertibleWithoutType(conditional.WhenTrue, target)
            || !IsConvertibleWithoutType(conditional.WhenFalse, target))
        {
            return ReportConditionalWithoutType(conditional);
        }
        return MakeConditional(Ternary, conditional.Condition, Convert(conditional.WhenTrue, target,
            Ternary.IfBody[0]), Convert(conditional.WhenFalse, target, Ternary.ElseBody![0]), target);
    }

    /* Reports "?:" which has no type of its own, nor gets one from where it is used. */
    internal BoundExpression ReportConditionalWithoutType(BoundConditional conditional)
    {
        ArgumentNullException.ThrowIfNull(conditional, nameof(conditional));

        _body.AddError(ErrorCreator.ConditionalWithoutType.CreateOptions(DescribeOperandType(conditional.WhenTrue),
            DescribeOperandType(conditional.WhenFalse)), conditional.Syntax!);
        return new BoundBadExpression(conditional.Syntax!, conditional);
    }

    /* "throw exception" as a value, where the parser lets one stand: the exception converted to the library's
     * Exception, as C# converts it to System.Exception. */
    private BoundExpression BindThrowExpression(ThrowStatement syntax)
    {
        BoundExpression Thrown = BindConvertedValue(syntax.StatementToThrow,
            _body.GetLibraryType(LibraryTypes.Exception));
        return Thrown.HasErrors ? new BoundBadExpression(syntax, Thrown) : new BoundThrowExpression(syntax, Thrown);
    }

    /* "left ?? right", as C# binds it (§12.15): the left value has to be able to be null, and the type is, in
     * order, a Nullable left value's value type when the right value converts to it, the left value's type when the
     * right value converts to it, or the right value's type when the left value converts to it. The right value
     * may be a throw, which gives the first two. */
    private BoundExpression BindNullCoalescing(BinaryOperatorStatement syntax)
    {
        BoundExpression Left = BindValue(syntax.Left);
        BoundExpression Right = BindValue(syntax.Right);
        if (Left.HasErrors || Right.HasErrors || (Left.Type is ErrorType) || (Right.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Left, Right);
        }
        if (IsDefaultLiteral(Left))
        {
            _body.AddError(ErrorCreator.DefaultWithoutType.CreateOptions(), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        SemanticType? LeftType = Left.Type;
        SemanticType? Underlying = (LeftType == null) ? null
            : _body.Context.Conversions.GetNullableUnderlying(LeftType);
        bool CanBeNull = (LeftType != null) && ((Underlying != null)
            || !_body.Context.Conversions.IsNonNullableValueType(LeftType));
        SemanticType? Type = null;
        if (CanBeNull && (Underlying != null) && IsConvertibleWithoutType(Right, Underlying))
        {
            Type = Underlying;
        }
        else if (CanBeNull && IsConvertibleWithoutType(Right, LeftType!))
        {
            Type = LeftType;
        }
        else if (CanBeNull && (Right.Type != null) && _body.Context.Conversions.ClassifyImplicit(
            new BoundDefault(syntax, Underlying ?? LeftType!, null), Right.Type).DoesExist)
        {
            Type = Right.Type;
        }

        if (Type == null)
        {
            _body.AddError(ErrorCreator.BinaryOperatorNotApplicable.CreateOptions(KGVL.OPERATOR_NULL_COALESCE,
                DescribeOperandType(Left), DescribeOperandType(Right)), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        BoundExpression NonNullLeft = new BoundDefault(syntax, Underlying ?? LeftType!, null);
        Conversion LeftConversion = (Type.Equals(LeftType)) ? Conversion.Identity
            : _body.Context.Conversions.ClassifyImplicit(NonNullLeft, Type);
        return new BoundNullCoalescing(syntax, Left, Convert(Right, Type, syntax.Right), LeftConversion, Type);
    }

    /* $"a{b}c", as C# binds it: a value substituted may be any value, which the code turns into text, one without a
     * type of its own taking object, as it would in C#; the whole is a string, and a constant when each value
     * substituted is a constant string other than null, as in C# since version 10, which Roslyn's checks show. */
    private BoundExpression BindInterpolatedString(InterpolatedStringStatement syntax)
    {
        SemanticType String = _body.GetLibraryType(LibraryTypes.String);
        SemanticType Object = _body.GetLibraryType(LibraryTypes.Object);
        List<BoundExpression> Parts = new();
        StringBuilder? Constant = new();
        bool HasErrors = false;
        foreach (InterpolatedStringSection Section in syntax.Sections)
        {
            if (Section.Text != null)
            {
                Parts.Add(new BoundLiteral(syntax, String, ConstantValue.FromString(Section.Text)));
                Constant?.Append(Section.Text);
                continue;
            }

            BoundExpression Value = BindValue(Section.Value!);
            if (((Value.Type == null) || (Value.Type is VoidType)) && !Value.HasErrors)
            {
                Value = Convert(Value, Object, Section.Value!);
            }
            HasErrors |= Value.HasErrors || (Value.Type is ErrorType);
            Parts.Add(Value);
            if ((Value.ConstantValue?.Kind == ConstantValueKind.String) && (Value.Type != null)
                && NumericTypes.IsLibraryType(Value.Type, LibraryTypes.String))
            {
                Constant?.Append(Value.ConstantValue.Text);
            }
            else
            {
                Constant = null;
            }
        }

        if (HasErrors)
        {
            return new BoundBadExpression(syntax, Parts.ToArray());
        }
        return new BoundInterpolatedString(syntax, Parts, String,
            (Constant == null) ? null : ConstantValue.FromString(Constant.ToString()));
    }

    /* "target ??= value", as C# binds it (§12.21.5): the target has to be able to be null, and the value converts
     * to a Nullable target's value type, which is then the type, or to the target's type. */
    private BoundExpression BindNullCoalescingAssignment(AssignmentStatement syntax)
    {
        (BoundExpression Written, BoundExpression Read)? Target = BindReadWriteTarget(syntax.Target,
            ErrorCreator.NotAssignable.CreateOptions());
        BoundExpression Value = BindValue(syntax.Value);
        if ((Target == null) || Value.HasErrors || (Value.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Value);
        }

        BoundExpression Written = Target.Value.Written;
        SemanticType TargetType = Written.Type!;
        SemanticType? Underlying = _body.Context.Conversions.GetNullableUnderlying(TargetType);
        if ((Underlying == null) && _body.Context.Conversions.IsNonNullableValueType(TargetType))
        {
            _body.AddError(ErrorCreator.BinaryOperatorNotApplicable.CreateOptions(KGVL.ASSIGN_NULL_COALESCE,
                DescribeOperandType(Written), DescribeOperandType(Value)), syntax);
            return new BoundBadExpression(syntax, Written, Value);
        }

        SemanticType Type = ((Underlying != null) && IsConvertibleWithoutType(Value, Underlying)) ? Underlying
            : TargetType;
        return new BoundNullCoalescingAssignment(syntax, Written, Convert(Value, Type, syntax.Value), Type);
    }

    /* "receiver?.rest", as C# binds it (§12.8.8): the receiver has to be able to be null, and the rest is bound on
     * it, as its value type when it is a Nullable, through a placeholder for it, the rest's type becoming a Nullable
     * when it is a value type which is not one. A "?." further on in the rest is bound the same way, on what comes
     * before it there. */
    private BoundExpression BindConditionalAccess(BinaryOperatorStatement syntax)
    {
        return BindConditionalAccessOn(BindValue(syntax.Left), syntax);
    }

    private BoundExpression BindConditionalAccessOn(BoundExpression receiver, BinaryOperatorStatement syntax)
    {
        if (receiver.HasErrors || (receiver.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, receiver);
        }

        SemanticType? ReceiverType = receiver.Type;
        SemanticType? Underlying = (ReceiverType == null) ? null
            : _body.Context.Conversions.GetNullableUnderlying(ReceiverType);
        if ((ReceiverType == null)
            || ((Underlying == null) && !Resolution.Hierarchy.IsReferenceType(ReceiverType)))
        {
            return Reject(receiver, syntax, ErrorCreator.UnaryOperatorNotApplicable.CreateOptions(
                KGVL.TYPE_NULLABLE_INDICATOR.ToString(), DescribeOperandType(receiver)));
        }

        BoundConditionalReceiver Placeholder = new(syntax.Left, Underlying ?? ReceiverType);
        BoundExpression WhenNotNull = syntax.Right is BinaryOperatorStatement
        {
            Operator: StatementOperator.ContinueIfNotNull
        } Further
            ? BindConditionalAccessOn(CheckValue(_body.Names.BindAccessOn(Placeholder, Further.Left)), Further)
            : CheckValue(_body.Names.BindAccessOn(Placeholder, syntax.Right));
        if (WhenNotNull.HasErrors || (WhenNotNull.Type == null) || (WhenNotNull.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, receiver, WhenNotNull);
        }

        SemanticType Type = _body.Context.Conversions.IsNonNullableValueType(WhenNotNull.Type)
            ? ((SemanticType?)Resolution.TypeReader.ReadKnownType(LibraryTypes.Nullable, WhenNotNull.Type)
                ?? ErrorType.Instance)
            : WhenNotNull.Type;
        return new BoundConditionalAccess(syntax, receiver, WhenNotNull, Type);
    }

    /* The operator a compound assignment's runs. */
    private static OverloadableOperator GetCompoundOperator(AssignmentOperator written)
    {
        return written switch
        {
            AssignmentOperator.AddAssign => OverloadableOperator.Addition,
            AssignmentOperator.SubtractAssign => OverloadableOperator.Subtraction,
            AssignmentOperator.MultiplyAssign => OverloadableOperator.Multiplication,
            AssignmentOperator.DivideAssign => OverloadableOperator.Division,
            AssignmentOperator.ModuloAssign => OverloadableOperator.Modulo,
            AssignmentOperator.BitwiseAndAssign => OverloadableOperator.BitwiseAnd,
            AssignmentOperator.BitwiseOrAssign => OverloadableOperator.BitwiseOr,
            AssignmentOperator.BitwiseXorAssign => OverloadableOperator.BitwiseXor,
            AssignmentOperator.LeftShiftAssign => OverloadableOperator.LeftShift,
            AssignmentOperator.RightShiftAssign => OverloadableOperator.RightShift,
            AssignmentOperator.UnsignedRightShiftAssign => OverloadableOperator.UnsignedRightShift,
            _ => throw new ArgumentException($"\"{written}\" is no compound assignment.", nameof(written))
        };
    }

    /* "target = value", whose value is converted to the target's type, which is the assignment's type. A target
     * which cannot be given a value is reported; the value is still bound, for its own mistakes. */
    private BoundExpression BindAssignment(AssignmentStatement syntax)
    {
        BoundExpression Target = BindAssignmentTarget(syntax.Target);
        if (Target.HasErrors)
        {
            BoundExpression Unconverted = BindValue(syntax.Value);
            return new BoundBadExpression(syntax, Target, Unconverted);
        }

        BoundExpression Value = BindConvertedValue(syntax.Value, Target.Type!);
        return new BoundAssignment(syntax, Target, Value, Target.Type!);
    }

    /* What a value is given to: a local, a parameter, a field, a property through its setter, or a structure's
     * "this". What cannot be given one is reported, as C# reports it. */
    private BoundExpression BindAssignmentTarget(Statement syntax)
    {
        return CheckAssignable(BindExpression(syntax), ErrorCreator.NotAssignable.CreateOptions());
    }

    /* What compound assignment, "++", "--" and "??=" work on: what can be given a value, and read, a property
     * through both of its accessors. The form given a value and the form read, or null when it has a mistake,
     * which has been reported, what is no variable as notVariable says. */
    private (BoundExpression Written, BoundExpression Read)? BindReadWriteTarget(Statement syntax,
        ErrorCreateOptions notVariable)
    {
        BoundExpression Written = CheckAssignable(BindExpression(syntax), notVariable);
        if (Written.HasErrors)
        {
            return null;
        }
        BoundExpression Read = (Written is BoundPropertyAccess Property) ? ReadProperty(Property) : Written;
        return Read.HasErrors ? null : (Written, Read);
    }

    /* Whether what is bound can be given a value, reported as C# reports it when it cannot, what is no variable at
     * all as notVariable says. */
    private BoundExpression CheckAssignable(BoundExpression Target, ErrorCreateOptions notVariable)
    {
        if (Target.HasErrors)
        {
            return Target;
        }

        switch (Target)
        {
            case BoundMethodGroup Group:
                return new BoundNotYetSupported(Group.Syntax!);

            case BoundTypeExpression TypeExpression:
                return Reject(Target, ErrorCreator.TypeOrNameSpaceAssigned.CreateOptions(
                    TypeExpression.Type!.ToString(), DescribeTypeKind(TypeExpression.Type)));

            case BoundNameSpaceExpression NameSpace:
                return Reject(Target, ErrorCreator.TypeOrNameSpaceAssigned.CreateOptions(NameSpace.Name,
                    KGVL.NAME_NAMESPACE));

            case BoundLocal { Local.IsConstant: true }:
                return Reject(Target, notVariable);

            case BoundLocal:
                return Target;

            case BoundParameter Parameter when Parameter.Parameter.Modifiers == FunctionParameterModifier.In:
                return Reject(Target, ErrorCreator.ReadOnlyParameterAssigned.CreateOptions(
                    Parameter.Parameter.SelfIdentifier.SourceCodeName));

            case BoundParameter:
                return Target;

            case BoundFieldAccess Field:
                return CheckAssignedField(Field);

            case BoundPropertyAccess Property:
                return WriteProperty(Property);

            case BoundThisReference This when !This.Type!.IsValueType:
                return Reject(Target, ErrorCreator.ThisAssigned.CreateOptions());

            case BoundThisReference when _body.IsThisReadOnly:
                return Reject(Target, ErrorCreator.ReadOnlyThisAssigned.CreateOptions(KGVL.KEYWORD_THIS));

            case BoundThisReference:
                return Target;

            default:
                return Reject(Target, notVariable);
        }
    }

    /* A field given a value: not a constant, a readonly one only where it is being made, and one of a value type's
     * value only when that value is stored somewhere it can change. */
    private BoundExpression CheckAssignedField(BoundFieldAccess field)
    {
        PackField Field = field.Field;
        string Name = MemberRelations.GetQualifiedDisplayName(Field);
        if (Field.HasModifier(PackMemberModifiers.Const))
        {
            return Reject(field, ErrorCreator.NotAssignable.CreateOptions());
        }
        if (Field.HasModifier(PackMemberModifiers.Readonly) && !IsBeingMade(Field, field.Receiver, true))
        {
            ErrorCreateOptions Error = (MemberRelations.GetHoldingMember(Field) == null)
                ? ErrorCreator.NameSpaceReadOnlyFieldAssigned.CreateOptions(Name)
                : (MemberRelations.IsWrittenStatic(Field)
                    ? ErrorCreator.StaticReadOnlyFieldAssigned.CreateOptions(Name)
                    : ErrorCreator.ReadOnlyFieldAssigned.CreateOptions(Name));
            return Reject(field, Error);
        }
        return CheckStorage(field, field.Receiver);
    }

    /* A property given a value, through its setter, written "set" or "init", which has to be usable here; an
     * "init" one only while the object is being made, unless the property is static, where "init" has been
     * reported as one it cannot have. A property with no setter which stores its value can be given one in a
     * constructor of the type declaring it, which writes what it stores, as C# allows it: reached in that very
     * type, so that a generic type's static constructor cannot set another instantiation's. */
    private BoundExpression WriteProperty(BoundPropertyAccess property)
    {
        PackProperty Property = property.Property;
        string Name = MemberRelations.GetQualifiedDisplayName(Property);
        PackFunction? Setter = FindAccessor(property, KGVL.KEYWORD_SET, true);
        if (Setter == null)
        {
            if (!MemberRelations.IsStoringProperty(Property) || !IsBeingMade(Property, property.Receiver, false)
                || !Equals(property.ContainingType, _body.ContainingType))
            {
                return Reject(property, ErrorCreator.PropertyWithoutSetter.CreateOptions(Name));
            }
        }
        else if (!_body.Context.Members.IsAccessible(Setter, _body.Member))
        {
            return Reject(property, ErrorCreator.AccessorInaccessible.CreateOptions(
                Setter.SelfIdentifier.SourceCodeName, Name,
                ModifierKeywords.FormatAccess(MemberRelations.GetEffectiveAccess(Setter))));
        }
        else if ((property.Receiver is BoundBaseReference) && IsAbstractAccessor(Setter))
        {
            return Reject(property, ErrorCreator.AbstractBaseMember.CreateOptions(Name));
        }
        else if ((Setter.SelfIdentifier.SourceCodeName == KGVL.KEYWORD_INIT)
            && !MemberRelations.IsStaticMember(Property) && !IsInitSetterUsable(Property, property.Receiver))
        {
            return Reject(property, ErrorCreator.InitOnlyAssigned.CreateOptions(Name));
        }

        BoundPropertyAccess Written = new(property.Syntax!, property.Receiver, Property, property.ContainingType,
            Setter, property.Type!);
        return CheckStorage(Written, property.Receiver);
    }

    /* A property read, through its getter, which it has to have, which has to be usable here, and which "base"
     * cannot reach when it is abstract. */
    private BoundExpression ReadProperty(BoundPropertyAccess property)
    {
        PackProperty Property = property.Property;
        string Name = MemberRelations.GetQualifiedDisplayName(Property);
        PackFunction? Getter = FindAccessor(property, KGVL.KEYWORD_GET, false);
        if (Getter == null)
        {
            return Reject(property, ErrorCreator.PropertyWithoutGetter.CreateOptions(Name));
        }
        if (!_body.Context.Members.IsAccessible(Getter, _body.Member))
        {
            return Reject(property, ErrorCreator.AccessorInaccessible.CreateOptions(
                Getter.SelfIdentifier.SourceCodeName, Name,
                ModifierKeywords.FormatAccess(MemberRelations.GetEffectiveAccess(Getter))));
        }
        if ((property.Receiver is BoundBaseReference) && IsAbstractAccessor(Getter))
        {
            return Reject(property, ErrorCreator.AbstractBaseMember.CreateOptions(Name));
        }
        return new BoundPropertyAccess(property.Syntax!, property.Receiver, Property, property.ContainingType,
            Getter, property.Type!);
    }

    /* A property's accessor of a keyword: its own, or for an override declaring none there, the one of what it
     * overrides, as in C#. In place, "set" and "init" are one place, the setter's. */
    private PackFunction? FindAccessor(BoundPropertyAccess property, string keyword, bool isInPlace)
    {
        PackProperty Property = property.Property;
        PackFunction? Own = isInPlace ? InheritedMembers.GetAccessorInPlace(Property, keyword)
            : InheritedMembers.GetAccessor(Property, keyword);
        if ((Own != null) || !Property.HasModifier(PackMemberModifiers.Override)
            || (property.ContainingType == null))
        {
            return Own;
        }

        DeclaredSignature Signature = Resolution.SignatureReader.Read(Property,
            TypeSubstitution.Of(property.ContainingType));
        return InheritedMembers.FindAccessor(Signature, property.ContainingType, keyword, isInPlace, _body.Member,
            Resolution);
    }

    /* An accessor of an abstract property, which has no body for "base" to run. */
    private bool IsAbstractAccessor(PackFunction accessor)
    {
        return (MemberRelations.GetHoldingMember(accessor) is PackMember Holder)
            && MemberRelations.IsAbstract(Holder);
    }

    /* Whether a member is being given a value while what it belongs to is being made: in a constructor of the
     * type declaring it, static for a static member, and for an instance member on the object being made; and
     * for an instance member, when allowed, in an "init" accessor of that type. */
    internal bool IsBeingMade(PackMember member, BoundExpression? receiver, bool isInitAccessorAllowed)
    {
        ArgumentNullException.ThrowIfNull(member, nameof(member));

        PackFunction? Function = _body.Function;
        if ((Function == null) || !ReferenceEquals(_body.ContainingType?.Declaration,
            MemberRelations.GetHoldingMember(member)))
        {
            return false;
        }

        bool IsStaticMember = MemberRelations.IsWrittenStatic(member);
        bool IsConstructor = (Function is PackConstructor)
            && (MemberRelations.IsWrittenStatic(Function) == IsStaticMember);
        bool IsInitAccessor = isInitAccessorAllowed && !IsStaticMember && MemberRelations.IsAccessor(Function)
            && (Function.SelfIdentifier.SourceCodeName == KGVL.KEYWORD_INIT);
        return (IsConstructor || IsInitAccessor) && (IsStaticMember || (receiver is BoundThisReference));
    }

    /* As in C#, an "init" setter works while an object is being made: in a constructor of the type declaring the
     * property or of one deriving from it, or in any "init" accessor of such a type, on the object being made,
     * named as "this" or "base". An object initializer is the other place, which binds it on its own. */
    private bool IsInitSetterUsable(PackProperty property, BoundExpression? receiver)
    {
        PackFunction? Function = _body.Function;
        PackMember? Holder = MemberRelations.GetHoldingMember(property);
        if ((Function == null) || (Holder == null) || (_body.ContainingType == null)
            || MemberRelations.IsWrittenStatic(Function)
            || !MemberRelations.IsDerivedOrSame(_body.ContainingType.Declaration, Holder, _body.Context.Bases))
        {
            return false;
        }

        bool IsInitAccessor = MemberRelations.IsAccessor(Function)
            && (Function.SelfIdentifier.SourceCodeName == KGVL.KEYWORD_INIT);
        return ((Function is PackConstructor) || IsInitAccessor)
            && (receiver is BoundThisReference or BoundBaseReference);
    }

    /* A member of a value type's value can only be given a value where that value is stored somewhere it can
     * change: a local, a parameter not passed "in", a field which is not readonly, or "this" of a structure in
     * code which may change it. The first link of the receivers which is none of those is reported, as C#
     * reports it. */
    private BoundExpression CheckStorage(BoundExpression target, BoundExpression? receiver)
    {
        string Name = DescribeValue(target);
        BoundExpression? Current = receiver;
        while ((Current?.Type != null) && Current.Type.IsValueType)
        {
            switch (Current)
            {
                case BoundLocal:
                    return target;

                case BoundParameter Parameter when Parameter.Parameter.Modifiers == FunctionParameterModifier.In:
                    return Reject(target, ErrorCreator.ReadOnlyParameterMemberAssigned.CreateOptions(
                        Parameter.Parameter.SelfIdentifier.SourceCodeName));

                case BoundParameter:
                    return target;

                case BoundThisReference when _body.IsThisReadOnly:
                    return Reject(target, ErrorCreator.ReadOnlyThisAssigned.CreateOptions(Name));

                case BoundThisReference:
                    return target;

                case BoundFieldAccess Field when Field.Field.HasModifier(PackMemberModifiers.Readonly)
                    && !IsBeingMade(Field.Field, Field.Receiver, true):
                    string FieldName = MemberRelations.GetQualifiedDisplayName(Field.Field);
                    return Reject(target, MemberRelations.IsStaticMember(Field.Field)
                        ? ErrorCreator.StaticReadOnlyFieldMemberModified.CreateOptions(FieldName)
                        : ErrorCreator.ReadOnlyFieldMemberModified.CreateOptions(FieldName));

                case BoundFieldAccess Field:
                    Current = Field.Receiver;
                    break;

                case BoundPropertyAccess Property:
                    return Reject(target, ErrorCreator.ModifiedCopy.CreateOptions(
                        MemberRelations.GetQualifiedDisplayName(Property.Property)));

                default:
                    return Reject(target, ErrorCreator.NotAssignable.CreateOptions());
            }
        }
        return target;
    }

    /* A field or property given a value, as messages name it. */
    private string DescribeValue(BoundExpression value)
    {
        return value switch
        {
            BoundFieldAccess Field => MemberRelations.GetQualifiedDisplayName(Field.Field),
            BoundPropertyAccess Property => MemberRelations.GetQualifiedDisplayName(Property.Property),
            _ => value.Type?.ToString() ?? string.Empty
        };
    }

    /* What a type standing where a value is needed is, as messages call it. */
    private string DescribeTypeKind(SemanticType type)
    {
        return (type is GenericParameterType) ? KGVL.NAME_GENERIC_PARAMETER : KGVL.NAME_TYPE;
    }

    /* Reports a mistake in what is bound, which is then a value with errors. */
    private BoundExpression Reject(BoundExpression bound, ErrorCreateOptions error)
    {
        _body.AddError(error, bound.Syntax!);
        return new BoundBadExpression(bound.Syntax!, bound);
    }

    /* Reports a mistake in a value made from an operand, at the value. */
    private BoundExpression Reject(BoundExpression operand, Statement syntax, ErrorCreateOptions error)
    {
        _body.AddError(error, syntax);
        return new BoundBadExpression(syntax, operand);
    }

    /* Why a value does not convert implicitly, as C# says it: through an ambiguous user-defined conversion; null
     * where a value type or a generic parameter is needed; a constant which does not fit, when a constant of its
     * type would convert if it did; a conversion which needs a cast; or none at all. */
    private void ReportConversion(BoundExpression value, SemanticType target, Conversion implicitConversion,
        Statement syntax)
    {
        string Source = value.Type?.ToString() ?? string.Empty;
        if (implicitConversion.IsAmbiguous)
        {
            ReportAmbiguousConversion(value, target, implicitConversion, syntax);
            return;
        }
        if ((value is BoundLiteral) && (value.ConstantValue?.Kind == ConstantValueKind.Null))
        {
            _body.AddError((target is GenericParameterType)
                ? ErrorCreator.NullToGenericParameter.CreateOptions(target.ToString())
                : ErrorCreator.NullToValueType.CreateOptions(target.ToString()), syntax);
            return;
        }

        /* An explicit conversion more than one operator could make still exists, as Roslyn sees it, which reports
         * the ambiguity only where the conversion is written. */
        Conversion Explicit = _body.Context.Conversions.ClassifyExplicitOnly(value, target);
        if ((Explicit.Kind == ConversionKind.ExplicitNumeric) && (value.ConstantValue != null)
            && _body.Context.Conversions.IsConstantConvertible(value.Type!, target))
        {
            _body.AddError(ErrorCreator.ConstantDoesNotFit.CreateOptions(value.ConstantValue.ToString(),
                target.ToString()), syntax);
        }
        else if (Explicit.DoesExist || Explicit.IsAmbiguous)
        {
            _body.AddError(ErrorCreator.ImplicitConversionNeedsCast.CreateOptions(Source,
                target.ToString()), syntax);
        }
        else
        {
            _body.AddError(ErrorCreator.NoImplicitConversion.CreateOptions(Source, target.ToString()), syntax);
        }
    }

    /* Why a value cannot be cast, as C# says it: through an ambiguous user-defined conversion; null to what cannot
     * hold it; or no conversion at all. */
    private void ReportCast(BoundExpression value, SemanticType target, Conversion conversion, Statement syntax)
    {
        if (conversion.IsAmbiguous)
        {
            ReportAmbiguousConversion(value, target, conversion, syntax);
            return;
        }
        if ((value is BoundLiteral) && (value.ConstantValue?.Kind == ConstantValueKind.Null))
        {
            _body.AddError((target is GenericParameterType)
                ? ErrorCreator.NullToGenericParameter.CreateOptions(target.ToString())
                : ErrorCreator.NullToValueType.CreateOptions(target.ToString()), syntax);
            return;
        }
        _body.AddError(ErrorCreator.NoExplicitConversion.CreateOptions(value.Type?.ToString() ?? string.Empty,
            target.ToString()), syntax);
    }

    private void ReportAmbiguousConversion(BoundExpression value, SemanticType target, Conversion conversion,
        Statement syntax)
    {
        _body.AddError(ErrorCreator.AmbiguousUserConversion.CreateOptions(value.Type?.ToString() ?? string.Empty,
            target.ToString(), DescribeOperator(conversion.AmbiguousMethods[0]),
            DescribeOperator(conversion.AmbiguousMethods[1])), syntax);
    }

    /* A conversion operator as messages name it, after its type and with what it converts from, since two can
     * differ only in that: "Meters.implicit operator Meters(int)". */
    private string DescribeOperator(PackFunction conversion)
    {
        return MemberRelations.GetQualifiedDisplayName(conversion) + KGVL.OPEN_PARENTHESIS
            + (conversion.Parameters.FirstOrDefault()?.Type?.ToString() ?? string.Empty) + KGVL.CLOSE_PARENTHESIS;
    }
}
