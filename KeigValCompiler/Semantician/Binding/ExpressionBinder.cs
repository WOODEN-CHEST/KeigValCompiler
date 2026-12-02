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


    // Internal static methods.
    /* The literal "null", which has no type of its own. */
    internal static bool IsNullLiteral(BoundExpression value)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        return (value.Type == null) && (value.ConstantValue?.Kind == ConstantValueKind.Null);
    }

    /* Whether a function is a static abstract or static virtual member of an interface, which C# lets only a
     * generic parameter constrained to the interface reach (CS8926). */
    internal static bool IsStaticAbstractOrVirtual(PackFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        return (MemberRelations.GetHoldingMember(function) is PackInterface)
            && MemberRelations.IsStaticMember(function)
            && function.HasAnyModifier(PackMemberModifiers.Abstract, PackMemberModifiers.Virtual);
    }

    /* A value's type as messages name it, or what it is when it has none: "null", a "? :" whose values have no
     * type in common, or "default" written alone. */
    internal static string DescribeType(BoundExpression value)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        if (value.Type != null)
        {
            return value.Type.ToString();
        }
        if (value is BoundConditional)
        {
            return $"{KGVL.TYPE_NULLABLE_INDICATOR} {KGVL.TERNARY_BRANCH_SEPARATOR}";
        }
        return IsNullLiteral(value) ? KGVL.KEYWORD_NULL : KGVL.KEYWORD_DEFAULT;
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
                => BindConditionalAccess(Access, true),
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
            CheckedExpressionStatement Checked => BindChecked(Checked),
            NamedFunctionCallStatement Call => _body.Calls.BindCall(_body.Names.BindCalledName(Call), Call),
            _ => new BoundNotYetSupported(syntax)
        };
    }

    /* A value written in the body, read. */
    internal BoundExpression BindValue(Statement syntax)
    {
        return CheckValue(BindExpression(syntax));
    }

    /* A value standing as a statement of its own, whose result nothing uses, as C# tells it: one not written in
     * brackets. A "?." there may reach a value of a generic parameter's type, which could not be made nullable, and
     * then gives nothing. */
    internal BoundExpression BindStatementValue(Statement syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax, nameof(syntax));

        if (!syntax.IsParenthesized
            && (syntax is BinaryOperatorStatement { Operator: StatementOperator.ContinueIfNotNull } Access))
        {
            return BindConditionalAccess(Access, false);
        }
        return BindValue(syntax);
    }

    /* A value written in the body, read and converted implicitly to the type it is needed as. */
    internal BoundExpression BindConvertedValue(Statement syntax, SemanticType target)
    {
        ArgumentNullException.ThrowIfNull(target, nameof(target));
        return Convert(BindValue(syntax), target, syntax);
    }

    /* The condition of an "if", a loop or "?:", converted implicitly to bool, as C# converts one, KGVL having no
     * "operator true". As Roslyn has it, "?:" with no type of its own which does not convert to bool is reported as
     * having none, and a literal true or false given to a bool there, which makes the condition always that, is
     * warned about, as a comparison was likely meant. */
    internal BoundExpression BindCondition(Statement syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax, nameof(syntax));

        SemanticType Boolean = _body.GetLibraryType(LibraryTypes.Boolean);
        BoundExpression Value = BindValue(syntax);
        if (Value.HasErrors || (Value.Type is ErrorType) || (Boolean is ErrorType))
        {
            return Value;
        }
        if ((Value is BoundConditional { Type: null } Conditional)
            && !_body.Context.Conversions.ClassifyImplicit(Value, Boolean).DoesExist)
        {
            return ReportConditionalWithoutType(Conditional);
        }
        if ((Value is BoundAssignment { Value: BoundLiteral Given }) && Boolean.Equals(Value.Type)
            && (Given.ConstantValue?.Kind == ConstantValueKind.Boolean))
        {
            _body.AddWarning(ErrorCreator.ConstantAssignedInCondition.CreateOptions(Given.ConstantValue.Boolean
                ? KGVL.KEYWORD_TRUE : KGVL.KEYWORD_FALSE), syntax);
        }
        return Convert(Value, Boolean, syntax);
    }

    /* A parameter's default value, converted to the parameter's type, as C# checks one (§15.6.2, as Roslyn has
     * it): known at compile time, and converting by one of the language's implicit conversions. A string, or a
     * value boxed, would be converted when the code runs, so a parameter of a reference type other than string
     * takes neither, and a Nullable's default value wraps no value of a structure. Each mistake is reported at the
     * value, in that order. A "?:" with no type of its own, which converts as a whole, is the value it chooses
     * (GetConstantChoice), and an interpolated string is the string it makes, which converts to TextComponent only by
     * its user-defined conversion, as Roslyn has it. Null when there is a mistake, or when the value has one of its
     * own, which has been reported. */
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

        BoundExpression Source = ConversionClassifier.IsInterpolatedString(Value)
            ? new BoundDefault(Syntax, Value.Type, null) : Value;
        Conversion Implicit = _body.Context.Conversions.ClassifyImplicit(Source, Type);
        SemanticType? Underlying = _body.Context.Conversions.GetNullableUnderlying(Type);
        ErrorCreateOptions? Error = null;
        if (!Implicit.DoesExist || (Implicit.Kind == ConversionKind.ImplicitUserDefined))
        {
            Error = ErrorCreator.DefaultValueWithoutConversion.CreateOptions(Name, Kind, MemberName,
                DescribeType(Value), Type.ToString());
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
        return Convert(GetConstantChoice(Value) ?? Value, Type, Syntax);
    }

    /* What is bound, as a value read: a type or a namespace is reported, as C# reports one where a value is
     * needed, and a property is read through its getter, which it has to have, and which has to be usable here. A
     * group of functions named without a call is not bound, and becomes BoundNotYetSupported. */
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
     * value or a type which has errors is left as it is. An interpolated string converted to a TextComponent is
     * made one part by part (BoundInterpolatedComponent). */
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
            return ConvertConditional(Conditional, target);
        }

        Conversion Implicit = _body.Context.Conversions.ClassifyImplicit(value, target);
        if (!Implicit.DoesExist)
        {
            ReportConversion(value, target, Implicit, syntax);
            return new BoundConversion(syntax, value, Implicit, target, false, _body.OverflowContext, null);
        }
        if (Implicit.Kind == ConversionKind.Identity)
        {
            return value;
        }
        if (Implicit.Kind == ConversionKind.DefaultLiteral)
        {
            return new BoundDefault(syntax, target, GetDefaultConstant(target));
        }
        if (Implicit.Kind == ConversionKind.InterpolatedString)
        {
            return new BoundInterpolatedComponent(syntax, value, target);
        }

        ConstantValue? Constant = ConstantFolder.FoldImplicitConversion(value.ConstantValue, Implicit, target);
        return new BoundConversion(syntax, value, Implicit, target, false, _body.OverflowContext, Constant);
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

    /* Reports "?:" which has no type of its own, nor gets one from where it is used. */
    internal BoundExpression ReportConditionalWithoutType(BoundConditional conditional)
    {
        ArgumentNullException.ThrowIfNull(conditional, nameof(conditional));

        _body.AddError(ErrorCreator.ConditionalWithoutType.CreateOptions(DescribeType(conditional.WhenTrue),
            DescribeType(conditional.WhenFalse)), conditional.Syntax!);
        return new BoundBadExpression(conditional.Syntax!, conditional);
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


    // Private static methods.
    /* Whether a default value is known when the code is compiled, as Roslyn decides it: a constant, or "?:" with no
     * type of its own which chooses one (GetConstantChoice), or a "default", cast or not, which a structure's default
     * value is, though it is no constant. A cast of a constant which gives no constant, as "(int?)5", is not, as in
     * Roslyn. */
    private static bool IsKnownWhenCompiled(BoundExpression value)
    {
        if (GetConstantChoice(value) != null)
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

    /* A value which is a constant, or what "?:" with no type of its own chooses when its condition is a constant
     * and its values are such values, which C# then takes for its constant, as in "true ? 1 : null"; null for
     * any other value. */
    private static BoundExpression? GetConstantChoice(BoundExpression value)
    {
        if (value.ConstantValue != null)
        {
            return value;
        }
        if ((value is not BoundConditional { Type: null } Conditional)
            || (Conditional.Condition.ConstantValue?.Kind != ConstantValueKind.Boolean))
        {
            return null;
        }

        BoundExpression? WhenTrue = GetConstantChoice(Conditional.WhenTrue);
        BoundExpression? WhenFalse = GetConstantChoice(Conditional.WhenFalse);
        if ((WhenTrue == null) || (WhenFalse == null))
        {
            return null;
        }
        return Conditional.Condition.ConstantValue.Boolean ? WhenTrue : WhenFalse;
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

    /* What both operands name, as messages name it, when they are the same variable, as Roslyn tells it for its
     * warning (IsSameLocalOrField), past the conversions on them which are implicit: the same local, the same
     * parameter, "this" both times, the same field of the same object, a static field of any, or the same enum
     * constant; null otherwise. */
    private static string? GetSameVariableName(BoundExpression left, BoundExpression right)
    {
        return IsSameVariable(left, right) ? DescribeVariable(StripImplicitConversions(left)) : null;
    }

    private static bool IsSameVariable(BoundExpression? first, BoundExpression? second)
    {
        if ((first == null) || (second == null))
        {
            return (first == null) && (second == null);
        }
        if (first.HasErrors || second.HasErrors)
        {
            return false;
        }

        return (StripImplicitConversions(first), StripImplicitConversions(second)) switch
        {
            (BoundLocal First, BoundLocal Second) => ReferenceEquals(First.Local, Second.Local),
            (BoundParameter First, BoundParameter Second) => ReferenceEquals(First.Parameter, Second.Parameter),
            (BoundThisReference, BoundThisReference) => true,
            (BoundFieldAccess First, BoundFieldAccess Second) => ReferenceEquals(First.Field, Second.Field)
                && Equals(First.ContainingType, Second.ContainingType)
                && (MemberRelations.IsStaticMember(First.Field) || IsSameVariable(First.Receiver, Second.Receiver)),
            (BoundEnumConstant First, BoundEnumConstant Second) => ReferenceEquals(First.Constant, Second.Constant),
            _ => false
        };
    }

    /* A value past the conversions on it which are implicit, as Roslyn strips them to tell whether two values are
     * the same variable: a cast making one included, but for a user-defined one, which C# makes an explicit one
     * when it is written as a cast. */
    private static BoundExpression StripImplicitConversions(BoundExpression value)
    {
        BoundExpression Current = value;
        while ((Current is BoundConversion Converted) && Converted.Conversion.IsImplicit
            && !(Converted.IsExplicitlyWritten && Converted.Conversion.IsUserDefined))
        {
            Current = Converted.Operand;
        }
        return Current;
    }

    /* A variable as the warning about comparing it with itself names it: a local or parameter by its name, a field
     * through what it belongs to, as written, and an enum constant through its enum. */
    private static string DescribeVariable(BoundExpression variable)
    {
        return variable switch
        {
            BoundLocal Local => Local.Local.Name,
            BoundParameter Parameter => Parameter.Parameter.SelfIdentifier.SourceCodeName,
            BoundThisReference => KGVL.KEYWORD_THIS,
            BoundFieldAccess { Receiver: BoundExpression Receiver } Field
                when !MemberRelations.IsStaticMember(Field.Field)
                    && (Receiver is not BoundThisReference { IsImplicit: true })
                => DescribeVariable(StripImplicitConversions(Receiver)) + KGVL.MEMBER_ACCESS
                    + Field.Field.SelfIdentifier.SourceCodeName,
            BoundFieldAccess Field => Field.Field.SelfIdentifier.SourceCodeName,
            BoundEnumConstant Constant => Constant.Type!.ToString() + KGVL.MEMBER_ACCESS + Constant.Constant.Name,
            _ => throw new ArgumentException($"\"{variable}\" names no variable.", nameof(variable))
        };
    }

    /* Whether a value compared as a reference is written as a cast to object, or is the constant null, which C#
     * gives no warning about comparing with a value of a type with an equality of its own. A cast to another type
     * still warns, as in Roslyn, which looks for the cast after the conversion to object. */
    private static bool IsMeantAsReference(BoundExpression value)
    {
        return ((value is BoundConversion { IsExplicitlyWritten: true } Cast)
                && NumericTypes.IsLibraryType(Cast.Type!, LibraryTypes.Object))
            || (value.ConstantValue?.Kind == ConstantValueKind.Null);
    }

    private static bool HasOwnOperator(SemanticType type, OverloadableOperator kind)
    {
        return (type is DeclaredType { Declaration: IOperatorOverloadHolder Holder })
            && Holder.OperatorOverloads[kind].Any();
    }

    /* "default" written alone, which takes its type from where it is used. */
    private static bool IsDefaultLiteral(BoundExpression value)
    {
        return value is BoundDefault { Type: null };
    }

    /* An operator overload resolution could choose, as messages name it, with what it takes. */
    private static string DescribeCandidate(OperatorCandidate candidate)
    {
        string Parameters = KGVL.OPEN_PARENTHESIS + string.Join(KGVL.COMMA + " ",
            candidate.ParameterTypes.Select(type => type.ToString())) + KGVL.CLOSE_PARENTHESIS;
        return (candidate.Method != null) ? MemberRelations.GetQualifiedDisplayName(candidate.Method) + Parameters
            : KGVL.KEYWORD_OPERATOR + " " + SignatureFormatter.GetOperatorSpelling(candidate.Operator) + Parameters;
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


    // Private methods.
    /* Whether the operator chosen is a static abstract or static virtual member of an interface found through a
     * value of no generic parameter's type, which C# reports (CS8926), as only a generic parameter constrained to
     * the interface reaches one; reported when it is. */
    private bool IsStaticAbstractOperatorMisused(OperatorCandidate chosen, IReadOnlyList<BoundExpression> operands,
        Statement syntax)
    {
        if ((chosen.Method == null) || !IsStaticAbstractOrVirtual(chosen.Method)
            || operands.Any(operand => operand.Type is GenericParameterType))
        {
            return false;
        }
        _body.AddError(ErrorCreator.StaticAbstractMemberNotThroughParameter.CreateOptions(
            MemberRelations.GetQualifiedDisplayName(chosen.Method)), syntax);
        return true;
    }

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

    /* "checked(value)" or "unchecked(value)": the value, bound in the overflow context the keyword makes, which
     * covers the operators and conversions written inside it, though not the code of the functions called there.
     * C# binds it as a value in brackets, so it is what the value is, a variable given a value or passed by
     * reference included, and a constant when the value is one; but a type or a namespace is reported. */
    private BoundExpression BindChecked(CheckedExpressionStatement syntax)
    {
        BoundExpression Value = _body.BindInOverflowContext(syntax.IsChecked, () => BindExpression(syntax.Value));
        return (Value is BoundTypeExpression or BoundNameSpaceExpression) ? CheckValue(Value) : Value;
    }

    /* "(T)value", converted as C# casts it: by its implicit conversion when it has one, otherwise by an explicit
     * one, either of which may be user-defined. A cast which no conversion makes is reported as C# reports it,
     * and so is a constant cast to a numeric type or an enum it does not fit (FoldCast). A "?:" with no type of its
     * own is given the type, as C# gives it since version 9, each of its values converted to it implicitly, and an
     * interpolated string cast to TextComponent is made one part by part, as C# makes an interpolated string handler
     * of one cast to the handler's type. */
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
        if (Value is BoundConditional { Type: null } Conditional)
        {
            BoundExpression Converted = ConvertConditional(Conditional, Target);
            return Converted.HasErrors ? new BoundBadExpression(syntax, Converted)
                : new BoundConversion(syntax, Converted, Conversion.Identity, Target, true, _body.OverflowContext,
                    Converted.ConstantValue);
        }

        Conversion Implicit = _body.Context.Conversions.ClassifyImplicit(Value, Target);
        if (Implicit.Kind == ConversionKind.DefaultLiteral)
        {
            return new BoundDefault(syntax, Target, GetDefaultConstant(Target));
        }
        if (Implicit.Kind == ConversionKind.InterpolatedString)
        {
            return new BoundConversion(syntax, new BoundInterpolatedComponent(syntax, Value, Target),
                Conversion.Identity, Target, true, _body.OverflowContext, null);
        }
        if (Implicit.DoesExist)
        {
            return new BoundConversion(syntax, Value, Implicit, Target, true, _body.OverflowContext,
                ConstantFolder.FoldImplicitConversion(Value.ConstantValue, Implicit, Target));
        }

        Conversion Explicit = _body.Context.Conversions.ClassifyExplicitOnly(Value, Target);
        if (!Explicit.DoesExist)
        {
            ReportCast(Value, Target, Explicit, syntax);
            return new BoundBadExpression(syntax, Value);
        }
        ConstantValue? Constant = FoldCast(Value, Explicit, Target, syntax, out bool IsOutOfRange);
        return IsOutOfRange ? new BoundBadExpression(syntax, Value)
            : new BoundConversion(syntax, Value, Explicit, Target, true, _body.OverflowContext, Constant);
    }

    /* A value cast by an explicit conversion, worked out when it is a constant, as C# works it out
     * (ConstantFolder.FoldExplicitConversion), and reported when it does not fit, as C# reports it: as a cast which
     * "unchecked" would make wrap around, or for a decimal, whose conversions to integers are checked in every
     * context, as a constant which does not fit. As in Roslyn, a constant put in a Nullable, or given to a
     * user-defined conversion, is converted in the same way to the value type, or to what the operator takes, and
     * has to fit it, though the result is no constant (GetConstantPart). */
    private ConstantValue? FoldCast(BoundExpression value, Conversion conversion, SemanticType target,
        Statement syntax, out bool isOutOfRange)
    {
        (Conversion Folded, SemanticType Converted) = GetConstantPart(value, conversion, target);
        ConstantValue? Constant = ConstantFolder.FoldExplicitConversion(value.ConstantValue, Folded, Converted,
            _body.OverflowContext, out isOutOfRange);
        if (isOutOfRange)
        {
            string Written = value.ConstantValue!.ToString();
            _body.AddError((value.ConstantValue.Kind == ConstantValueKind.Decimal)
                ? ErrorCreator.ConstantDoesNotFit.CreateOptions(Written, Converted.ToString())
                : ErrorCreator.ConstantCastDoesNotFit.CreateOptions(Written, Converted.ToString()), syntax);
        }
        return ReferenceEquals(Folded, conversion) ? Constant : null;
    }

    /* The part of a conversion which converts a value as a constant, with the type it converts it to: before a
     * user-defined conversion's operator, the conversion to what the operator takes, and inside a nullable conversion
     * of a value other than null, the conversion between the value types; otherwise the whole conversion. */
    private (Conversion Conversion, SemanticType Target) GetConstantPart(BoundExpression value, Conversion conversion,
        SemanticType target)
    {
        if (conversion.IsUserDefined && (conversion.Before != null) && (conversion.FromType != null))
        {
            return GetConstantPart(value, conversion.Before, conversion.FromType);
        }
        if ((conversion.Kind == ConversionKind.ExplicitNullable) && (conversion.Underlying != null)
            && (value.ConstantValue?.Kind != ConstantValueKind.Null)
            && (_body.Context.Conversions.GetNullableUnderlying(target) is SemanticType Underlying))
        {
            return GetConstantPart(value, conversion.Underlying, Underlying);
        }
        return (conversion, target);
    }

    /* "value is T", a bool which is never a constant. As C# does, it warns when the types alone decide the answer,
     * and when T is a static class, which nothing is. The value has to have a type of its own, or be null, and T
     * cannot be a reference type a '?' annotates, as in C#. */
    private BoundExpression BindIs(BinaryOperatorStatement syntax)
    {
        SemanticType? Target = BindTestedType((TypeOfStatement)syntax.Right, out bool IsStaticClass);
        BoundExpression Value = BindValue(syntax.Left);
        if ((Target == null) || Value.HasErrors || (Value.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Value);
        }
        if (RejectWithoutOwnType(Value, syntax) is BoundExpression Typeless)
        {
            return Typeless;
        }
        if (IsAnnotatedReferenceType(Target))
        {
            return Reject(Value, syntax, ErrorCreator.IsNullableReferenceType.CreateOptions(Target.ToString(),
                Target.WithNullableAnnotation(false).ToString()));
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
     * new value, between numeric or enum types inside Nullables, always gives null, which C# warns about. The value
     * has to have a type of its own, or be null, and T cannot be a reference type a '?' annotates, as in C#. */
    private BoundExpression BindAs(BinaryOperatorStatement syntax)
    {
        SemanticType? Target = BindTestedType((TypeOfStatement)syntax.Right, out bool IsStaticClass);
        BoundExpression Value = BindValue(syntax.Left);
        if ((Target == null) || Value.HasErrors || (Value.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Value);
        }
        if (RejectWithoutOwnType(Value, syntax) is BoundExpression Typeless)
        {
            return Typeless;
        }
        if (IsAnnotatedReferenceType(Target))
        {
            return Reject(Value, syntax, ErrorCreator.AsNullableReferenceType.CreateOptions(Target.ToString(),
                Target.WithNullableAnnotation(false).ToString()));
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
            return Reject(Value, syntax, ErrorCreator.AsWithoutConversion.CreateOptions(DescribeType(Value),
                Target.ToString()));
        }
        if ((Value.Type != null) && (Value.ConstantValue?.Kind == ConstantValueKind.Null))
        {
            _body.AddWarning(ErrorCreator.AsOfNull.CreateOptions(Target.ToString()), syntax);
        }
        else if ((Found.Kind is ConversionKind.ImplicitNullable or ConversionKind.ExplicitNullable)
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

    /* A reference type a '?' annotates, which "is" and "as" cannot take, as in C#. */
    private bool IsAnnotatedReferenceType(SemanticType type)
    {
        return type.IsNullableAnnotated && Resolution.Hierarchy.IsReferenceType(type);
    }

    /* Reports a value used where it has to have a type of its own and has none, as C# reports it: "default"
     * written alone, or "?:" whose values have no type in common. Null for any other value, the literal null
     * included, which each caller takes as C# takes it. */
    private BoundExpression? RejectWithoutOwnType(BoundExpression value, Statement syntax)
    {
        if (IsDefaultLiteral(value))
        {
            return Reject(value, syntax, ErrorCreator.DefaultWithoutType.CreateOptions());
        }
        return (value is BoundConditional { Type: null } Conditional)
            ? new BoundBadExpression(syntax, ReportConditionalWithoutType(Conditional)) : null;
    }

    /* What "value is T" always gives when the types decide it, as Roslyn works it out for its warnings, or null
     * when only running the code can tell: false for null, for types no conversion joins, and through a numeric or
     * enum conversion, or a nullable one around a numeric conversion, which would make another value; true for a
     * value which cannot be null, a constant other than null or one of a value type which is not a Nullable, of a
     * type which is T, or wraps or boxes into it. */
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

        bool IsNeverNull = (value.ConstantValue != null) || (Resolution.Hierarchy.IsValueType(value.Type)
            && (_body.Context.Conversions.GetNullableUnderlying(value.Type) == null));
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

    /* An operator on one value, "-x", "+x", "!x" or "~x", which C# finds as it finds any (OperatorResolver), its
     * operand converted to what it takes; a constant when C# says it is one, an integer one which overflows being
     * an error. As in C#, a minus written straight before the literal 2147483648, or 9223372036854775808, makes
     * int's or long's smallest value, which that literal alone is too large to be, and nothing negates a ulong,
     * which C#'s table of operators rejects before any conversion is tried: a constant one would otherwise convert
     * to decimal, by KGVL's own rule. */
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

        /* As in C#, a unary operator gives "default" written alone, or "?:" with no type of its own, no type, and the
         * literal null has none to find the operator by. */
        OverloadableOperator Kind = GetOverloadableOperator(syntax.Operator)!.Value;
        string Spelling = SignatureFormatter.GetOperatorSpelling(Kind);
        if (RejectWithoutOwnType(Operand, syntax) is BoundExpression Typeless)
        {
            return Typeless;
        }
        if (IsNullLiteral(Operand))
        {
            return Reject(Operand, syntax, ErrorCreator.OperatorOnTypelessValue.CreateOptions(Spelling,
                KGVL.KEYWORD_NULL));
        }
        if ((Kind == OverloadableOperator.Negation) && IsUnsignedLong(Operand.Type))
        {
            return Reject(Operand, syntax, ErrorCreator.UnaryOperatorNotApplicable.CreateOptions(Spelling,
                DescribeType(Operand)));
        }

        OverloadResult<OperatorCandidate> Result = _body.Context.Operators.ResolveUnary(Kind, Operand);
        if (Result.Best == null)
        {
            return Reject(Operand, syntax, Result.IsAmbiguous
                ? ErrorCreator.UnaryOperatorAmbiguous.CreateOptions(Spelling, DescribeType(Operand),
                    DescribeCandidate(Result.Applicable[0]), DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.UnaryOperatorNotApplicable.CreateOptions(Spelling, DescribeType(Operand)));
        }

        OperatorCandidate Chosen = Result.Best;
        if (IsStaticAbstractOperatorMisused(Chosen, new[] { Operand }, syntax))
        {
            return new BoundBadExpression(syntax, Operand);
        }
        BoundExpression Converted = Convert(Operand, Chosen.ParameterTypes[0], syntax.Operand);
        ConstantValue? Constant = ConstantFolder.FoldOperator(Chosen, new[] { Converted.ConstantValue },
            _body.OverflowContext, out ConstantFoldError Error);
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
            Chosen.IsLifted, _body.OverflowContext, Chosen.ReturnType, Constant);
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

    /* A ulong, or a Nullable of one. */
    private bool IsUnsignedLong(SemanticType? type)
    {
        return (type != null) && NumericTypes.IsLibraryType(_body.Context.Conversions.GetNullableUnderlying(type)
            ?? type, LibraryTypes.UInt64);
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
                ? ErrorCreator.BinaryOperatorAmbiguous.CreateOptions(Spelling, DescribeType(Left),
                    DescribeType(Right), DescribeCandidate(Result.Applicable[0]),
                    DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.BinaryOperatorNotApplicable.CreateOptions(Spelling, DescribeType(Left),
                    DescribeType(Right)), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        OperatorCandidate Chosen = Result.Best;
        if (IsStaticAbstractOperatorMisused(Chosen, new[] { Left, Right }, syntax))
        {
            return new BoundBadExpression(syntax, Left, Right);
        }
        BoundExpression ConvertedLeft = Convert(Left, Chosen.ParameterTypes[0], syntax.Left);
        BoundExpression ConvertedRight = Convert(Right, Chosen.ParameterTypes[1], syntax.Right);
        ConstantValue? Constant = ConstantFolder.FoldOperator(Chosen, new[] { ConvertedLeft.ConstantValue,
            ConvertedRight.ConstantValue }, _body.OverflowContext, out ConstantFoldError Error);
        if (Error != ConstantFoldError.None)
        {
            return RejectConstant(Error, Chosen.ReturnType, syntax, ConvertedLeft, ConvertedRight);
        }
        Constant ??= ConstantFolder.FoldNullableEquality(Chosen, ConvertedLeft, ConvertedRight);
        WarnAboutComparison(syntax, Chosen, Left, Right);
        WarnAboutLiftedNull(syntax, Chosen, ConvertedLeft, ConvertedRight);
        return new BoundBinaryOperator(syntax, syntax.Operator, ConvertedLeft, ConvertedRight, Chosen.Source,
            Chosen.Method, Chosen.IsLifted, _body.OverflowContext, Chosen.ReturnType, Constant);
    }

    /* "null == null" and "null != null": constants, which C# works out without looking for an operator, two nulls
     * being the same reference. */
    private BoundExpression BindNullEquality(BinaryOperatorStatement syntax, OverloadableOperator kind,
        BoundExpression left, BoundExpression right)
    {
        SemanticType Object = _body.GetLibraryType(LibraryTypes.Object);
        return new BoundBinaryOperator(syntax, syntax.Operator, Convert(left, Object, syntax.Left),
            Convert(right, Object, syntax.Right), OperatorSource.ReferenceEquality, null, false,
            _body.OverflowContext, _body.GetLibraryType(LibraryTypes.Boolean),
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
        /* As in C#, each value is bound with no type to convert it to, so one with no type of its own is rejected. */
        BoundExpression? LeftTypeless = RejectWithoutOwnType(Left, syntax);
        BoundExpression? RightTypeless = RejectWithoutOwnType(Right, syntax);
        if ((LeftTypeless != null) || (RightTypeless != null))
        {
            return new BoundBadExpression(syntax, LeftTypeless ?? Left, RightTypeless ?? Right);
        }

        SemanticType Boolean = _body.GetLibraryType(LibraryTypes.Boolean);
        if (!_body.Context.Conversions.ClassifyImplicit(Left, Boolean).DoesExist
            || !_body.Context.Conversions.ClassifyImplicit(Right, Boolean).DoesExist)
        {
            string Spelling = (syntax.Operator == StatementOperator.ConditionalAnd) ? KGVL.OPERATOR_CONDITIONAL_AND
                : KGVL.OPERATOR_CONDITIONAL_OR;
            _body.AddError(ErrorCreator.LogicalOperatorNotBoolean.CreateOptions(Spelling,
                DescribeType(Left), DescribeType(Right)), syntax);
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
            OperatorSource.Logical, null, false, _body.OverflowContext, Boolean, Constant);
    }

    /* C#'s warnings about comparisons which can tell nothing, each on its own, as Roslyn gives them: something
     * compared with itself (CS1718), an integer compared with a constant its type cannot hold (CS0652), and
     * references compared where one's type has an equality of its own, which is not the one used (CS0252 and
     * CS0253). The operands are as written, before their conversions. A value which is never null compared with null
     * is WarnAboutLiftedNull's. */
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
        if ((chosen.Source == OperatorSource.Declared) && !chosen.IsLifted
            && ((GetConstantOutsideType(left, right) ?? GetConstantOutsideType(right, left))
                is (string, SemanticType) Outside))
        {
            _body.AddWarning(ErrorCreator.ComparisonOutsideRange.CreateOptions(Outside.Item1,
                Outside.Item2.ToString()), syntax);
        }
        if ((chosen.Source == OperatorSource.ReferenceEquality) && (left.Type != null) && (right.Type != null))
        {
            WarnAboutReferenceComparison(syntax, chosen.Operator, left, right);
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

    /* A constant integer compared with a value of an integer type which cannot hold it, with that type. As in C#,
     * char's values are not compared so, though they are numbers. */
    private (string, SemanticType)? GetConstantOutsideType(BoundExpression constant, BoundExpression value)
    {
        if ((constant.ConstantValue?.Kind != ConstantValueKind.Integer) || (value.ConstantValue != null)
            || (value.Type == null))
        {
            return null;
        }
        LibraryType? Type = NumericTypes.GetLibraryType(value.Type);
        bool IsIntegral = (Type != null) && LibraryTypes.Integers.Contains(Type);
        if (!IsIntegral || NumericTypes.IsInRange(constant.ConstantValue.Integer, Type!))
        {
            return null;
        }
        return (constant.ConstantValue.ToString(), value.Type);
    }

    /* References compared where exactly one side's type has its own equality operator, which goes unused, since
     * the other side is not of that type; the warning says which side to cast, as C#'s does. As in C#, there is no
     * warning when that other side is written as a cast, which says that references are meant, or is the constant
     * null. */
    private void WarnAboutReferenceComparison(BinaryOperatorStatement syntax, OverloadableOperator kind,
        BoundExpression left, BoundExpression right)
    {
        bool IsLeftOwn = HasOwnOperator(left.Type!, kind);
        bool IsRightOwn = HasOwnOperator(right.Type!, kind);
        string Spelling = SignatureFormatter.GetOperatorSpelling(kind);
        if (IsLeftOwn && !IsRightOwn && !IsMeantAsReference(right))
        {
            _body.AddWarning(ErrorCreator.ReferenceComparisonCastRight.CreateOptions(left.Type!.ToString(),
                Spelling), syntax);
        }
        else if (IsRightOwn && !IsLeftOwn && !IsMeantAsReference(left))
        {
            _body.AddWarning(ErrorCreator.ReferenceComparisonCastLeft.CreateOptions(right.Type!.ToString(),
                Spelling), syntax);
        }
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
                ? ErrorCreator.BinaryOperatorAmbiguous.CreateOptions(Spelling, DescribeType(Read),
                    DescribeType(Value), DescribeCandidate(Result.Applicable[0]),
                    DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.BinaryOperatorNotApplicable.CreateOptions(Spelling, DescribeType(Read),
                    DescribeType(Value)), syntax);
            return new BoundBadExpression(syntax, Written, Value);
        }

        OperatorCandidate Chosen = Result.Best;
        if (IsStaticAbstractOperatorMisused(Chosen, new[] { Read, Value }, syntax))
        {
            return new BoundBadExpression(syntax, Written, Value);
        }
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
            else if (IsPredefined && !IsValueFitting)
            {
                /* As in Roslyn, what is reported is the value's own conversion, which has to be implicit. */
                if (Value is BoundConditional { Type: null } Conditional)
                {
                    ConvertConditional(Conditional, TargetType);
                }
                else
                {
                    ReportConversion(Value, TargetType, _body.Context.Conversions.ClassifyImplicit(Value,
                        TargetType), syntax);
                }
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
            Chosen.IsLifted, LeftConversion, ResultConversion, _body.OverflowContext, TargetType);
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
                ? ErrorCreator.UnaryOperatorAmbiguous.CreateOptions(Spelling, DescribeType(Read),
                    DescribeCandidate(Result.Applicable[0]), DescribeCandidate(Result.Applicable[1]))
                : ErrorCreator.UnaryOperatorNotApplicable.CreateOptions(Spelling, DescribeType(Read)));
        }

        OperatorCandidate Chosen = Result.Best;
        if (IsStaticAbstractOperatorMisused(Chosen, new[] { Read }, syntax))
        {
            return new BoundBadExpression(syntax, Written);
        }
        BoundExpression OperatorResult = new BoundDefault(syntax, Chosen.ReturnType, null);
        Conversion Back = _body.Context.Conversions.ClassifyImplicit(OperatorResult, Written.Type!);
        if (!Back.DoesExist)
        {
            ReportConversion(OperatorResult, Written.Type!, Back, syntax);
            return new BoundBadExpression(syntax, Written);
        }
        return new BoundIncrementOperator(syntax, Written, IsIncrement, syntax.IsPrefix, Chosen.Source, Chosen.Method,
            Chosen.IsLifted, _body.OverflowContext, Written.Type!);
    }

    /* "condition ? whenTrue : whenFalse", the condition converted to bool as any condition is (BindCondition). Its
     * type is the one of the two values' types the other value converts to implicitly, as C# picks it (§12.18); with
     * none, it has no type of its own, and takes the one it is converted to, as C# allows since version 9. A constant
     * when all three are. */
    private BoundExpression BindConditional(TernaryStatement syntax)
    {
        BoundExpression Condition = BindCondition(syntax.Condition);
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

    /* The type of "?:", as Roslyn finds it (BestTypeInferrer): the candidates are each value's type which the other
     * value converts to implicitly, as a value, so that a constant's own conversions count, as an int constant's to
     * a smaller integer type or zero's to an enum do; of two different candidates, the one the other converts to
     * implicitly, as a type, and not back. A value with no type of its own, null, "default", a throw or "?:" with
     * none, offers no candidate. None when no candidate is better than the other. */
    private SemanticType? GetConditionalType(BoundExpression whenTrue, BoundExpression whenFalse, Statement syntax)
    {
        List<SemanticType> Candidates = new();
        if ((whenTrue.Type != null) && IsImplicitlyConvertible(whenFalse, whenTrue.Type))
        {
            Candidates.Add(whenTrue.Type);
        }
        if ((whenFalse.Type != null) && IsImplicitlyConvertible(whenTrue, whenFalse.Type))
        {
            Candidates.Add(whenFalse.Type);
        }
        if (Candidates.Count < 2)
        {
            return Candidates.FirstOrDefault();
        }

        SemanticType First = Candidates[0];
        SemanticType Second = Candidates[1];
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

    /* Whether a value converts to a type implicitly, a throw converting to every type. */
    private bool IsImplicitlyConvertible(BoundExpression value, SemanticType target)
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
     * converted to it (ConvertBranch). */
    private BoundExpression ConvertConditional(BoundConditional conditional, SemanticType target)
    {
        TernaryStatement Ternary = (TernaryStatement)conditional.Syntax!;
        return MakeConditional(Ternary, conditional.Condition, ConvertBranch(conditional.WhenTrue, target,
            Ternary.IfBody[0]), ConvertBranch(conditional.WhenFalse, target, Ternary.ElseBody![0]), target);
    }

    /* A value of a "?:" with no type of its own converted to the type the "?:" is given. As Roslyn reports it, one
     * with no implicit conversion has none, though a cast could convert it or a constant of it fit; the literal null
     * where no null can be, an ambiguous conversion and anything else are reported as any value converted is. */
    private BoundExpression ConvertBranch(BoundExpression value, SemanticType target, Statement syntax)
    {
        if (value.HasErrors || (value.Type is ErrorType) || (value is BoundThrowExpression)
            || (value is BoundConditional { Type: null }) || IsNullLiteral(value))
        {
            return Convert(value, target, syntax);
        }
        Conversion Implicit = _body.Context.Conversions.ClassifyImplicit(value, target);
        if (Implicit.DoesExist || Implicit.IsAmbiguous)
        {
            return Convert(value, target, syntax);
        }
        _body.AddError(ErrorCreator.NoImplicitConversion.CreateOptions(DescribeType(value), target.ToString()),
            syntax);
        return new BoundConversion(syntax, value, Implicit, target, false, _body.OverflowContext, null);
    }

    /* "throw exception" as a value, where the parser lets one stand: the exception converted to the library's
     * Exception, as C# converts it to System.Exception. */
    private BoundExpression BindThrowExpression(ThrowStatement syntax)
    {
        BoundExpression Thrown = BindConvertedValue(syntax.StatementToThrow,
            _body.GetLibraryType(LibraryTypes.Exception));
        return Thrown.HasErrors ? new BoundBadExpression(syntax, Thrown) : new BoundThrowExpression(syntax, Thrown);
    }

    /* "left ?? right", as C# binds it (§12.15): the left value has to be able to be null, and to have a type of its
     * own unless it is the literal null, and the type is, in order, a Nullable left value's value type when the
     * right value converts to it, the left value's type when the right value converts to it, or the right value's
     * type when the left value, or a Nullable's value, converts to it, which is all the literal null can give. The
     * right value may be a throw, which gives the first two. An interpolated string on the left converts as a string
     * does, never part by part, as C# makes it a string before it looks at the right value. */
    private BoundExpression BindNullCoalescing(BinaryOperatorStatement syntax)
    {
        BoundExpression Left = BindValue(syntax.Left);
        BoundExpression Right = BindValue(syntax.Right);
        if (Left.HasErrors || Right.HasErrors || (Left.Type is ErrorType) || (Right.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, Left, Right);
        }
        if (RejectWithoutOwnType(Left, syntax) is BoundExpression Typeless)
        {
            return new BoundBadExpression(syntax, Typeless, Right);
        }

        SemanticType? LeftType = Left.Type;
        SemanticType? Underlying = (LeftType == null) ? null
            : _body.Context.Conversions.GetNullableUnderlying(LeftType);
        if ((LeftType != null) && (Underlying == null) && _body.Context.Conversions.IsNonNullableValueType(LeftType))
        {
            _body.AddError(ErrorCreator.OperatorOnValueNeverNull.CreateOptions(KGVL.OPERATOR_NULL_COALESCE,
                LeftType.ToString()), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        BoundExpression NonNullLeft = (Underlying != null) ? new BoundDefault(syntax, Underlying, null)
            : (ConversionClassifier.IsInterpolatedString(Left) ? new BoundDefault(syntax, LeftType, null) : Left);
        SemanticType? Type = null;
        if ((Underlying != null) && IsImplicitlyConvertible(Right, Underlying))
        {
            Type = Underlying;
        }
        else if ((LeftType != null) && IsImplicitlyConvertible(Right, LeftType))
        {
            Type = LeftType;
        }
        else if ((Right.Type != null)
            && _body.Context.Conversions.ClassifyImplicit(NonNullLeft, Right.Type).DoesExist)
        {
            Type = Right.Type;
        }

        if (Type == null)
        {
            _body.AddError(ErrorCreator.NullCoalescingWithoutConversion.CreateOptions(DescribeType(Left),
                DescribeType(Right)), syntax);
            return new BoundBadExpression(syntax, Left, Right);
        }

        Conversion LeftConversion = Type.Equals(LeftType) ? Conversion.Identity
            : _body.Context.Conversions.ClassifyImplicit(NonNullLeft, Type);
        return new BoundNullCoalescing(syntax, Left, Convert(Right, Type, syntax.Right), LeftConversion, Type);
    }

    /* $"a{b}c", as C# binds it: a value substituted may be any value, which the code turns into text, one without a
     * type of its own taking object, as it would in C#; the whole is a string, and a constant when each value
     * substituted is a constant string other than null, as in C# since version 10, which Roslyn's checks show.
     * Converted to a TextComponent, it is made one part by part instead (BoundInterpolatedComponent). */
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
            _body.AddError(ErrorCreator.OperatorOnValueNeverNull.CreateOptions(KGVL.ASSIGN_NULL_COALESCE,
                TargetType.ToString()), syntax);
            return new BoundBadExpression(syntax, Written, Value);
        }

        SemanticType? Type = ((Underlying != null) && IsImplicitlyConvertible(Value, Underlying)) ? Underlying
            : (IsImplicitlyConvertible(Value, TargetType) ? TargetType : null);
        if (Type == null)
        {
            _body.AddError(ErrorCreator.NullCoalescingAssignmentWithoutConversion.CreateOptions(
                TargetType.ToString(), DescribeType(Value)), syntax);
            return new BoundBadExpression(syntax, Written, Value);
        }
        return new BoundNullCoalescingAssignment(syntax, Written, Convert(Value, Type, syntax.Value), Type);
    }

    /* "receiver?.rest", as C# binds it (§12.8.8): the receiver has to have a type of its own, and be able to be
     * null, and the rest is bound on it, as its value type when it is a Nullable, through a placeholder for it, the
     * rest's type becoming a Nullable when it is a value type which is not one. A "?." further on in the rest is
     * bound the same way, on what comes before it there. A rest of a generic parameter's type, which may be either
     * kind of type, cannot be made nullable, which C# reports unless nothing uses the result, which then gives
     * nothing; only the last "?." of a statement of its own can be unused so. */
    private BoundExpression BindConditionalAccess(BinaryOperatorStatement syntax, bool isResultUsed)
    {
        return BindConditionalAccessOn(BindValue(syntax.Left), syntax, isResultUsed);
    }

    private BoundExpression BindConditionalAccessOn(BoundExpression receiver, BinaryOperatorStatement syntax,
        bool isResultUsed)
    {
        if (receiver.HasErrors || (receiver.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, receiver);
        }
        if (RejectWithoutOwnType(receiver, syntax) is BoundExpression Typeless)
        {
            return Typeless;
        }
        if (receiver.Type == null)
        {
            return Reject(receiver, syntax, ErrorCreator.MemberAccessOnNull.CreateOptions());
        }
        if (receiver.Type is VoidType)
        {
            return Reject(receiver, syntax, ErrorCreator.MemberAccessOnVoid.CreateOptions());
        }

        SemanticType ReceiverType = receiver.Type;
        SemanticType? Underlying = _body.Context.Conversions.GetNullableUnderlying(ReceiverType);
        if ((Underlying == null) && _body.Context.Conversions.IsNonNullableValueType(ReceiverType))
        {
            return Reject(receiver, syntax, ErrorCreator.OperatorOnValueNeverNull.CreateOptions(
                KGVL.OPERATOR_CONDITIONAL_ACCESS, ReceiverType.ToString()));
        }

        BoundConditionalReceiver Placeholder = new(syntax.Left, Underlying ?? ReceiverType);
        BoundExpression WhenNotNull = syntax.Right is BinaryOperatorStatement
        {
            Operator: StatementOperator.ContinueIfNotNull
        } Further
            ? BindConditionalAccessOn(CheckValue(_body.Names.BindAccessOn(Placeholder, Further.Left)), Further, true)
            : CheckValue(_body.Names.BindAccessOn(Placeholder, syntax.Right));
        if (WhenNotNull.HasErrors || (WhenNotNull.Type == null) || (WhenNotNull.Type is ErrorType))
        {
            return new BoundBadExpression(syntax, receiver, WhenNotNull);
        }

        SemanticType AccessType = WhenNotNull.Type;
        if ((AccessType is GenericParameterType) && !Resolution.Hierarchy.IsReferenceType(AccessType)
            && !Resolution.Hierarchy.IsValueType(AccessType))
        {
            if (!isResultUsed)
            {
                return new BoundConditionalAccess(syntax, receiver, WhenNotNull, VoidType.Instance);
            }
            _body.AddError(ErrorCreator.ConditionalAccessToGenericParameter.CreateOptions(AccessType.ToString()),
                syntax);
            return new BoundBadExpression(syntax, receiver, WhenNotNull);
        }

        SemanticType Type = _body.Context.Conversions.IsNonNullableValueType(AccessType)
            ? ((SemanticType?)Resolution.TypeReader.ReadKnownType(LibraryTypes.Nullable, AccessType)
                ?? ErrorType.Instance)
            : AccessType;
        return new BoundConditionalAccess(syntax, receiver, WhenNotNull, Type);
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
    private BoundExpression CheckAssignable(BoundExpression target, ErrorCreateOptions notVariable)
    {
        if (target.HasErrors)
        {
            return target;
        }

        switch (target)
        {
            case BoundMethodGroup Group:
                return new BoundNotYetSupported(Group.Syntax!);

            case BoundTypeExpression TypeExpression:
                return Reject(target, ErrorCreator.TypeOrNameSpaceAssigned.CreateOptions(
                    TypeExpression.Type!.ToString(), DescribeTypeKind(TypeExpression.Type)));

            case BoundNameSpaceExpression NameSpace:
                return Reject(target, ErrorCreator.TypeOrNameSpaceAssigned.CreateOptions(NameSpace.Name,
                    KGVL.NAME_NAMESPACE));

            case BoundLocal { Local.IsConstant: true }:
                return Reject(target, notVariable);

            case BoundLocal:
                return target;

            case BoundParameter Parameter when Parameter.Parameter.Modifiers == FunctionParameterModifier.In:
                return Reject(target, ErrorCreator.ReadOnlyParameterAssigned.CreateOptions(
                    Parameter.Parameter.SelfIdentifier.SourceCodeName));

            case BoundParameter:
                return target;

            case BoundFieldAccess Field:
                return CheckAssignedField(Field, notVariable);

            case BoundPropertyAccess Property:
                return WriteProperty(Property);

            case BoundThisReference This when !This.Type!.IsValueType:
                return Reject(target, ErrorCreator.ThisAssigned.CreateOptions());

            case BoundThisReference when _body.IsThisReadOnly:
                return Reject(target, ErrorCreator.ReadOnlyThisAssigned.CreateOptions(KGVL.KEYWORD_THIS));

            case BoundThisReference:
                return target;

            default:
                return Reject(target, notVariable);
        }
    }

    /* A field given a value: not a constant, which is no variable, as notVariable says, a readonly one only where
     * it is being made, and one of a value type's value only when that value is stored somewhere it can change. */
    private BoundExpression CheckAssignedField(BoundFieldAccess field, ErrorCreateOptions notVariable)
    {
        PackField Field = field.Field;
        string Name = MemberRelations.GetQualifiedDisplayName(Field);
        if (Field.HasModifier(PackMemberModifiers.Const))
        {
            return Reject(field, notVariable);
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
        string Source = DescribeType(value);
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
        _body.AddError(ErrorCreator.NoExplicitConversion.CreateOptions(DescribeType(value), target.ToString()),
            syntax);
    }

    private void ReportAmbiguousConversion(BoundExpression value, SemanticType target, Conversion conversion,
        Statement syntax)
    {
        _body.AddError(ErrorCreator.AmbiguousUserConversion.CreateOptions(DescribeType(value), target.ToString(),
            DescribeOperator(conversion.AmbiguousMethods[0]),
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
