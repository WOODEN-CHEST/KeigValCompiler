using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* What binding every body of one resolution shares: the resolution's context, the pieces built on it, which
 * look types, members and conversions up, and the starting values of fields. A constant field's value is
 * needed wherever the field is named, which may be before the pass binding every body reaches it, so a field's
 * starting value is bound when first needed, and once. */
internal sealed class BodyBindingContext
{
    // Static fields.
    /* How deep working out one constant may need others worked out first, each waiting on the next. Real
     * programs stay far below it; far enough past it, the waiting constants would run out of stack. */
    internal const int MAX_CONSTANT_DEPTH = 100;


    // Internal fields.
    internal PackResolutionContext Resolution { get; private init; }

    /* What derives from what, once every base list is resolved, as bodies see it. */
    internal IBaseTypeSource Bases { get; private init; }

    /* Resolves the types written in bodies. */
    internal TypeNameResolver TypeNames { get; private init; }
    internal MemberLookup Members { get; private init; }
    internal ConversionClassifier Conversions { get; private init; }
    internal OverloadResolver Overloads { get; private init; }
    internal OperatorResolver Operators { get; private init; }


    // Private fields.
    /* The fields whose starting values are being bound, and the enum constants whose values are being worked out,
     * which a constant needing its own value comes back to. */
    private readonly HashSet<PackField> _fieldsBeingBound = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<PackEnumerationConstant> _enumConstantsBeingWorkedOut =
        new(ReferenceEqualityComparer.Instance);

    /* The members whose parameters' default values have been bound, or are being. */
    private readonly HashSet<PackMember> _membersWithDefaultValues = new(ReferenceEqualityComparer.Instance);

    /* How many constants, fields and enum constants alike, are waiting on the one being worked out. */
    private int WaitingConstantCount => _fieldsBeingBound.Count + _enumConstantsBeingWorkedOut.Count;


    // Constructors.
    internal BodyBindingContext(PackResolutionContext resolution)
    {
        Resolution = resolution ?? throw new ArgumentNullException(nameof(resolution));
        Bases = new ResolvedBaseTypes();
        TypeNames = new(resolution, Bases);
        Members = new(resolution, Bases);
        Conversions = new(resolution);
        Overloads = new(Conversions, resolution.Hierarchy);
        Operators = new(resolution, Conversions, Overloads);
    }


    // Internal methods.
    /* Binds a field's starting value, unless that has been done. A constant field whose value needs its own,
     * through the constants its value names, is reported here, once, and has no value. Constants waiting on
     * each other deeper than the limit stop resolution, having reported it, as base lists do. */
    internal void BindFieldInitializer(PackField field)
    {
        ArgumentNullException.ThrowIfNull(field, nameof(field));

        if ((field.InitialValue == null) || (field.BoundInitialValue != null))
        {
            return;
        }
        if (!_fieldsBeingBound.Add(field))
        {
            Resolution.AddError(Resolution.ErrorCreator.CircularConstant.CreateOptions(
                field.SelfIdentifier.SourceCodeName), field);
            return;
        }
        if (WaitingConstantCount > MAX_CONSTANT_DEPTH)
        {
            Resolution.AddError(Resolution.ErrorCreator.ConstantsTooDeep.CreateOptions(
                MemberRelations.GetQualifiedDisplayName(field), MAX_CONSTANT_DEPTH), field);
            throw new ResolutionStoppedException();
        }

        /* A constant of a type no constant can have has been reported, and is given no value. */
        BodyBinder Binder = new(this, field);
        field.BoundInitialValue = Binder.BindFieldInitializer(field);
        if (field.HasModifier(PackMemberModifiers.Const)
            && (Resolution.TypeReader.Read(field.Type) is SemanticType Type)
            && FieldTypeChecker.IsConstantType(Type))
        {
            field.ConstantValue = Binder.GetConstantInitializerValue(field.BoundInitialValue,
                field.SelfIdentifier.SourceCodeName, field.InitialValue);
        }
        _fieldsBeingBound.Remove(field);
    }

    /* Binds the default values of a member's parameters, a function's, an indexer's or a delegate's, each
     * converted to its parameter's type, for calls leaving arguments out, unless that has been done. A call in a
     * constant's value may need them before the pass binding them reaches the member. A parameter passed by "ref"
     * or "out", or a "params" one, can have none, which has been reported, and what is written for it is left
     * alone. */
    internal void BindDefaultValues(PackMember member)
    {
        ArgumentNullException.ThrowIfNull(member, nameof(member));

        FunctionParameterCollection? Parameters = MemberRelations.GetParameters(member);
        if ((Parameters == null) || !Parameters.Any(parameter => parameter.DefaultValue != null)
            || !_membersWithDefaultValues.Add(member))
        {
            return;
        }

        const FunctionParameterModifier WITHOUT_DEFAULT = FunctionParameterModifier.Ref
            | FunctionParameterModifier.Out | FunctionParameterModifier.Params;
        BodyBinder Binder = new(this, member, true);
        foreach (FunctionParameter Parameter in Parameters.Where(parameter => (parameter.DefaultValue != null)
            && ((parameter.Modifiers & WITHOUT_DEFAULT) == FunctionParameterModifier.None)))
        {
            Parameter.BoundDefaultValue = Binder.Expressions.BindDefaultValue(Parameter);
        }
    }

    /* A constant field's value, binding its starting value first if that is not done yet. Null when it is no
     * constant, or its value could not be had, which has been reported. */
    internal ConstantValue? GetConstantValue(PackField field)
    {
        ArgumentNullException.ThrowIfNull(field, nameof(field));

        if (!field.HasModifier(PackMemberModifiers.Const))
        {
            return null;
        }
        BindFieldInitializer(field);
        return field.ConstantValue;
    }

    /* An enum constant's value, working it out first if that is not done: its own value converted to int, or the
     * previous constant's plus one, the first's being zero, as in C#. A constant with no value of its own needs
     * those before it back to the nearest which has one, or the first; they are worked out from there, in order,
     * so that each counting on finds the one before it done, rather than the constants of a long enum each waiting
     * on the one before. Null when the value could not be had, which has been reported. */
    internal ConstantValue? GetEnumConstantValue(PackEnumerationConstant constant, PackEnumeration enumeration)
    {
        ArgumentNullException.ThrowIfNull(constant, nameof(constant));
        ArgumentNullException.ThrowIfNull(enumeration, nameof(enumeration));

        int Index = 0;
        while (!ReferenceEquals(enumeration.Constants[Index], constant))
        {
            Index++;
        }
        int Start = Index;
        while ((Start > 0) && (enumeration.Constants[Start].ValueExpression == null))
        {
            Start--;
        }
        for (int Next = Start; Next <= Index; Next++)
        {
            WorkOutEnumConstant(enumeration, Next);
        }
        return constant.Value;
    }


    // Private methods.
    /* As with constant fields, a constant whose value needs its own is reported, once, at the constant found
     * being worked out, and has no value; one which then has none, through it, is not reported again. */
    private void WorkOutEnumConstant(PackEnumeration enumeration, int index)
    {
        PackEnumerationConstant Constant = enumeration.Constants[index];
        if (Constant.IsValueWorkedOut)
        {
            return;
        }
        if (!_enumConstantsBeingWorkedOut.Add(Constant))
        {
            AddEnumConstantError(Resolution.ErrorCreator.CircularConstant.CreateOptions(
                GetEnumConstantName(enumeration, Constant)), enumeration, Constant);
            return;
        }
        if (WaitingConstantCount > MAX_CONSTANT_DEPTH)
        {
            AddEnumConstantError(Resolution.ErrorCreator.ConstantsTooDeep.CreateOptions(
                GetEnumConstantName(enumeration, Constant), MAX_CONSTANT_DEPTH), enumeration, Constant);
            throw new ResolutionStoppedException();
        }

        Constant.Value = (Constant.ValueExpression != null) ? BindEnumConstantValue(enumeration, Constant)
            : CountOn(enumeration, index);
        Constant.IsValueWorkedOut = true;
        _enumConstantsBeingWorkedOut.Remove(Constant);
    }

    /* A value written for an enum constant, which has to be a constant converting implicitly to int, the type of
     * an enum's values, as in C#. */
    private ConstantValue? BindEnumConstantValue(PackEnumeration enumeration, PackEnumerationConstant constant)
    {
        BodyBinder Binder = new(this, enumeration);
        BoundExpression Value = Binder.Expressions.BindConvertedValue(constant.ValueExpression!,
            Binder.GetLibraryType(LibraryTypes.Int32));
        return Binder.GetConstantInitializerValue(Value, GetEnumConstantName(enumeration, constant),
            constant.ValueExpression!);
    }

    /* The value of an enum constant with none of its own: zero for the first, and the previous constant's plus
     * one for any other, which has to fit an int. The previous constant is worked out already, unless it is
     * waiting on this one, which was reported when it was found being worked out. */
    private ConstantValue? CountOn(PackEnumeration enumeration, int index)
    {
        if (index == 0)
        {
            return ConstantValue.FromInteger(0);
        }

        PackEnumerationConstant Previous = enumeration.Constants[index - 1];
        if (!Previous.IsValueWorkedOut || (Previous.Value == null))
        {
            return null;
        }

        Int128 Next = Previous.Value.Integer + 1;
        if (!NumericTypes.IsInRange(Next, LibraryTypes.Int32))
        {
            PackEnumerationConstant Constant = enumeration.Constants[index];
            AddEnumConstantError(Resolution.ErrorCreator.EnumConstantTooLarge.CreateOptions(
                GetEnumConstantName(enumeration, Constant)), enumeration, Constant);
            return null;
        }
        return ConstantValue.FromInteger(Next);
    }

    private void AddEnumConstantError(ErrorCreateOptions error, PackEnumeration enumeration,
        PackEnumerationConstant constant)
    {
        Resolution.AddError(error, enumeration.SourceFile, constant.SourceFileOrigin);
    }

    /* An enum constant as messages name it, after its enum, as C# does. */
    private string GetEnumConstantName(PackEnumeration enumeration, PackEnumerationConstant constant)
    {
        return MemberRelations.GetDisplayName(enumeration) + KGVL.MEMBER_ACCESS + constant.Name;
    }
}
