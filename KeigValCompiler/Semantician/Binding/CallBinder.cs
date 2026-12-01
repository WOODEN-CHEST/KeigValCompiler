using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* Binds calls, as C# binds them (§12.8.10). The name a call is written with stands for a group of functions
 * (BoundMethodGroup), and overload resolution chooses among them (OverloadResolver.ResolveCall), each argument
 * bound first as it is written: a value, or for one written with "ref", "out" or "in", a variable. As in C#, a
 * call with a mistake in an argument reports nothing of its own, and a call which finds no function reports why,
 * in the order Roslyn weighs the reasons. The function chosen is given each argument converted to its parameter's
 * type, the default values of the parameters left out, and for a "params" parameter given its values one by one,
 * an array of them.
 *
 * A generic function is given the type arguments written for it, which have to satisfy its constraints. A call
 * to a generic function written without them, whose type arguments would be inferred, and a call to a value of a
 * delegate type, are bound by later steps. A call to what is no function, nor a value of a delegate type, is
 * reported as C# reports it. */
internal sealed class CallBinder
{
    // Private fields.
    private readonly BodyBinder _body;
    private PackResolutionContext Resolution => _body.Resolution;
    private ErrorRepository ErrorCreator => _body.Resolution.ErrorCreator;


    // Constructors.
    internal CallBinder(BodyBinder body)
    {
        _body = body ?? throw new ArgumentNullException(nameof(body));
    }


    // Internal static methods.
    /* The name a call is written with, as a name on its own with the type arguments written for it, so that it
     * is looked up as any name is. It stands for the call's name while that is bound, and belongs to no parse
     * tree. */
    internal static IdentifiableAccessStatement GetCalledName(NamedFunctionCallStatement call)
    {
        ArgumentNullException.ThrowIfNull(call, nameof(call));
        return new(call.FunctionName) { GenericArguments = call.GenericArguments, Origin = call.Origin };
    }


    // Internal methods.
    /* A call to what the name it is written with was bound to: a group of functions, or what cannot be called,
     * which is reported. The arguments are bound in any case, for their own mistakes. */
    internal BoundExpression BindCall(BoundExpression callee, NamedFunctionCallStatement call)
    {
        ArgumentNullException.ThrowIfNull(callee, nameof(callee));
        ArgumentNullException.ThrowIfNull(call, nameof(call));

        List<CallArgument> Arguments = BindArguments(call);
        BoundExpression[] Parts = Arguments.Select(argument => argument.Value).Prepend(callee).ToArray();
        if ((callee is BoundMethodGroup Group) && (!Group.HasErrors || (Group.ValueMessages != null)))
        {
            return BindGroupCall(Group, call, Arguments, Parts);
        }
        return callee.HasErrors ? new BoundBadExpression(call, Parts) : ReportNotCallable(callee, call, Parts);
    }


    // Private methods.
    /* Each argument as written: its value, or the variable it passes "ref", "out" or "in". */
    private List<CallArgument> BindArguments(NamedFunctionCallStatement call)
    {
        List<CallArgument> Arguments = new();
        foreach (FunctionArgument Argument in call.Arguments)
        {
            BoundExpression Value = (Argument.Modifier == FunctionParameterModifier.None)
                ? _body.Expressions.BindValue(Argument.Value) : BindVariableArgument(Argument);
            Arguments.Add(new(Argument.Value, Value, Argument.Name?.SourceCodeName, Argument.Modifier));
        }
        return Arguments;
    }

    /* An argument written with "ref", "out" or "in", which has to be a variable, as C# requires it, the function
     * being given the variable itself: a local which is not a constant, a parameter, a field which is not a
     * constant, or a structure's "this" in code which may change it. "ref" and "out" let the function give it a
     * value, so they take no parameter passed "in", and no readonly field outside the constructors making its
     * object; "in" takes those, the function only reading it. */
    private BoundExpression BindVariableArgument(FunctionArgument argument)
    {
        BoundExpression Value = _body.Expressions.BindExpression(argument.Value);
        if (Value is BoundMethodGroup)
        {
            return new BoundNotYetSupported(argument.Value);
        }
        if (Value is BoundTypeExpression or BoundNameSpaceExpression)
        {
            return _body.Expressions.CheckValue(Value);
        }
        if (Value.HasErrors)
        {
            return Value;
        }

        bool IsIn = argument.Modifier == FunctionParameterModifier.In;
        ErrorCreateOptions NotVariable = IsIn ? ErrorCreator.InArgumentNotVariable.CreateOptions()
            : ErrorCreator.ReferenceArgumentNotVariable.CreateOptions();
        ErrorCreateOptions? Error = Value switch
        {
            BoundLocal { Local.IsConstant: true } => NotVariable,
            BoundLocal => null,
            BoundParameter Parameter when !IsIn && (Parameter.Parameter.Modifiers == FunctionParameterModifier.In)
                => ErrorCreator.ReferenceArgumentInParameter.CreateOptions(
                    Parameter.Parameter.SelfIdentifier.SourceCodeName),
            BoundParameter => null,
            BoundFieldAccess Field => CheckFieldArgument(Field, IsIn, NotVariable),
            BoundPropertyAccess Property => IsIn ? NotVariable : ErrorCreator.ReferenceArgumentProperty.CreateOptions(
                MemberRelations.GetQualifiedDisplayName(Property.Property)),
            BoundThisReference This when !IsIn && (!This.Type!.IsValueType || _body.IsThisReadOnly)
                => ErrorCreator.ReferenceArgumentThis.CreateOptions(),
            BoundThisReference => null,
            _ => NotVariable
        };
        if (Error is ErrorCreateOptions Found)
        {
            _body.AddError(Found, argument.Value);
            return new BoundBadExpression(argument.Value, Value);
        }
        return Value;
    }

    /* A field passed "ref", "out" or "in": not a constant, and for "ref" and "out" not readonly, unless it is
     * being given its value where its object is made. */
    private ErrorCreateOptions? CheckFieldArgument(BoundFieldAccess field, bool isIn, ErrorCreateOptions notVariable)
    {
        PackField Field = field.Field;
        if (Field.HasModifier(PackMemberModifiers.Const))
        {
            return notVariable;
        }
        if (isIn || !Field.HasModifier(PackMemberModifiers.Readonly)
            || _body.Expressions.IsBeingMade(Field, field.Receiver, true))
        {
            return null;
        }
        string Name = MemberRelations.GetQualifiedDisplayName(Field);
        return MemberRelations.IsStaticMember(Field)
            ? ErrorCreator.ReferenceArgumentStaticReadOnlyField.CreateOptions(Name)
            : ErrorCreator.ReferenceArgumentReadOnlyField.CreateOptions(Name);
    }

    /* A call to a group of functions, its arguments bound: to the function overload resolution chooses among
     * those of the group, given the type arguments written for it. */
    private BoundExpression BindGroupCall(BoundMethodGroup group,
        NamedFunctionCallStatement call,
        List<CallArgument> arguments,
        BoundExpression[] parts)
    {
        if (arguments.Any(argument => argument.Value.HasErrors || (argument.Value.Type is ErrorType)))
        {
            return new BoundBadExpression(call, parts);
        }
        SemanticType[]? TypeArguments = ReadTypeArguments(group.Name, call);
        if (TypeArguments == null)
        {
            return new BoundBadExpression(call, parts);
        }
        if ((TypeArguments.Length == 0) && group.Functions.Any(found => found.Function.GenericParameters.Count > 0))
        {
            return new BoundNotYetSupported(call);
        }

        List<CallCandidate>? Candidates = MakeCandidates(group, TypeArguments);
        if (Candidates == null)
        {
            return new BoundBadExpression(call, parts);
        }
        CallResolution Result = _body.Context.Overloads.ResolveCall(Candidates, arguments,
            candidate => IsReachable(group, candidate.Function));
        if (Result.Best == null)
        {
            ReportFailure(group, call, arguments, Result);
            return new BoundBadExpression(call, parts);
        }
        return MakeCall(group, call, arguments, Result.Best, parts);
    }

    /* The type arguments written for the functions, each resolved where it is written and checked as any written
     * type is, and none a static class; null when one could not be resolved or is wrong, which has been
     * reported. */
    private SemanticType[]? ReadTypeArguments(IdentifiableAccessStatement name, NamedFunctionCallStatement call)
    {
        SemanticType[] Arguments = name.GenericArguments.Select(argument => _body.ReadType(argument, call))
            .ToArray();
        if (Arguments.Any(argument => argument is ErrorType))
        {
            return null;
        }

        string Kind = MemberRelations.GetKindName(_body.Member);
        string MemberName = MemberRelations.GetDisplayName(_body.Member);
        string Written = name.MemberIdentifier.SourceCodeName + KGVL.GENERIC_TYPE_START
            + string.Join(KGVL.COMMA + " ", name.GenericArguments.Select(argument => argument.ToString()))
            + KGVL.GENERIC_TYPE_END;
        bool IsWrong = false;
        foreach (TypeTargetIdentifier Argument in name.GenericArguments)
        {
            if (StaticClassUsageChecker.IsStaticClass(Argument) && (Argument.ArrayRank == 0))
            {
                _body.AddError(ErrorCreator.StaticClassAsTypeArgument.CreateOptions(Kind, MemberName,
                    Argument.ToString(), Written), call);
                IsWrong = true;
            }
            IsWrong = _body.CheckWrittenType(Argument, Kind, MemberName, call) || IsWrong;
        }
        return IsWrong ? null : Arguments;
    }

    /* Each function of the group, as the call sees it; null when the types of one could not all be read, which
     * has been reported with its declaration. */
    private List<CallCandidate>? MakeCandidates(BoundMethodGroup group, SemanticType[] typeArguments)
    {
        List<CallCandidate> Candidates = new();
        foreach ((PackFunction Function, DeclaredType? Holder) in group.Functions)
        {
            TypeSubstitution Substitution = (Holder != null) ? TypeSubstitution.Of(Holder) : new();
            foreach ((GenericTypeParameter Parameter, SemanticType Argument) in Function.GenericParameters
                .Zip(typeArguments))
            {
                Substitution.Add(Parameter, Argument);
            }
            DeclaredSignature Signature = Resolution.SignatureReader.Read(Function, Substitution);
            DeclaredSignature Declared = Resolution.SignatureReader.Read(Function, new());
            if (!Signature.IsComplete)
            {
                return null;
            }

            List<ErrorCreateOptions> ConstraintErrors = new();
            if (typeArguments.Length > 0)
            {
                ConstraintChecker.CheckGivenArguments(Function, Holder, typeArguments,
                    DescribeWithTypeArguments(Function, typeArguments), Resolution, ConstraintErrors.Add);
            }
            PackFunction Owner = FindNearestOverride(Function, Holder, group.InstanceReceiver?.Type);
            Candidates.Add(new(Function, Holder, typeArguments, Owner, Owner.Parameters.ToList(),
                Signature.ParameterTypes, Declared.ParameterTypes, Signature.Type ?? VoidType.Instance,
                ConstraintErrors, GetParamsElementType(Function, Signature)));
        }
        return Candidates;
    }

    /* The element type of a function's "params" parameter's array, as the call sees it, or null for a function
     * without one. */
    private static SemanticType? GetParamsElementType(PackFunction function, DeclaredSignature signature)
    {
        FunctionParameter? Last = function.Parameters.LastOrDefault();
        if ((Last == null) || !Last.Modifiers.HasFlag(FunctionParameterModifier.Params)
            || (signature.ParameterTypes[^1] is not DeclaredType { TypeArguments.Count: 1 } ArrayType)
            || (ArrayType.LibraryType != LibraryTypes.Array))
        {
            return null;
        }
        return ArrayType.TypeArguments[0];
    }

    /* The function itself, or for a virtual or abstract one called on a value of a class or a structure, its
     * nearest override, from the value's type back to the type declaring the function: as in C#, a call names its
     * parameters, and takes their default values, as that override declares them, and a call through "base" runs
     * its body. */
    private PackFunction FindNearestOverride(PackFunction function, DeclaredType? holder, SemanticType? receiverType)
    {
        if ((holder == null) || (receiverType is not DeclaredType { Declaration: PackClass or PackStruct } Receiver)
            || !function.HasAnyModifier(PackMemberModifiers.Virtual, PackMemberModifiers.Abstract))
        {
            return function;
        }

        foreach (DeclaredType Type in Resolution.Hierarchy.GetBaseClasses(Receiver).Prepend(Receiver))
        {
            if (ReferenceEquals(Type.Declaration, holder.Declaration))
            {
                break;
            }
            PackFunction? Override = ((IPackFunctionHolder)Type.Declaration).Functions.FirstOrDefault(
                candidate => candidate.HasModifier(PackMemberModifiers.Override)
                    && (candidate.SelfIdentifier.SourceCodeName == function.SelfIdentifier.SourceCodeName)
                    && IsOverriding(candidate, Type, function));
            if (Override != null)
            {
                return Override;
            }
        }
        return function;
    }

    /* Whether an override overrides a function, directly or through the overrides between them. */
    private bool IsOverriding(PackFunction candidate, DeclaredType holder, PackFunction overridden)
    {
        DeclaredSignature? Current = Resolution.SignatureReader.Read(candidate, TypeSubstitution.Of(holder));
        DeclaredType? CurrentHolder = holder;
        HashSet<PackMember> Followed = new(ReferenceEqualityComparer.Instance);
        while ((Current != null) && (CurrentHolder != null) && Followed.Add(Current.Member))
        {
            if (ReferenceEquals(Current.Member, overridden))
            {
                return true;
            }
            if (!Current.Member.HasModifier(PackMemberModifiers.Override))
            {
                return false;
            }
            OverrideLookup Lookup = InheritedMembers.FindOverridden(Current, CurrentHolder, Current.Member,
                Resolution);
            Current = Lookup.Overridden;
            CurrentHolder = Lookup.Holder;
        }
        return false;
    }

    /* Whether a function of the group can be reached where it is named: a static one where the name reaches
     * static functions, and an instance one where there is an object for it to run on. */
    private static bool IsReachable(BoundMethodGroup group, PackFunction function)
    {
        return MemberRelations.IsStaticMember(function) ? group.IsStaticReachable : (group.InstanceReceiver != null);
    }

    /* The call to the function overload resolution chose: run on the object the group reaches, unless the
     * function is static, which as C# requires is not abstract when "base" reaches it; each argument converted to
     * its parameter's type, and the parameters given no argument filled in. */
    private BoundExpression MakeCall(BoundMethodGroup group,
        NamedFunctionCallStatement call,
        List<CallArgument> arguments,
        ArgumentMatch chosen,
        BoundExpression[] parts)
    {
        CallCandidate Candidate = chosen.Candidate;
        PackFunction Function = Candidate.Function;
        BoundExpression? Receiver = null;
        if (!MemberRelations.IsStaticMember(Function))
        {
            if (group.ValueMessages != null)
            {
                _body.ReportHeld(group.ValueMessages);
            }
            Receiver = group.InstanceReceiver!;
            if (Receiver.HasErrors)
            {
                return new BoundBadExpression(call, parts);
            }
        }
        if ((Receiver is BoundBaseReference Base)
            && MemberRelations.IsAbstract(FindNearestOverride(Function, Candidate.ContainingType, Base.Type)))
        {
            _body.AddError(ErrorCreator.AbstractBaseMember.CreateOptions(
                MemberRelations.GetQualifiedDisplayName(Function)), call);
            return new BoundBadExpression(call, parts);
        }

        int ParameterCount = Candidate.Parameters.Count;
        BoundExpression?[] Converted = new BoundExpression?[ParameterCount];
        FunctionParameterModifier[] Passing = new FunctionParameterModifier[ParameterCount];
        List<int> RunOrder = new();
        List<BoundExpression> ParamsElements = new();
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            CallArgument Argument = arguments[Index];
            int Position = chosen.ParameterPositions[Index];
            if (!RunOrder.Contains(Position))
            {
                RunOrder.Add(Position);
            }
            if (chosen.IsParamsElement(Position))
            {
                ParamsElements.Add(_body.Expressions.Convert(Argument.Value, Candidate.ParamsElementType!,
                    Argument.Syntax));
                continue;
            }

            FunctionParameterModifier ParameterPassing = Candidate.GetPassing(Position);
            if ((Argument.Passing == FunctionParameterModifier.Ref)
                && (ParameterPassing == FunctionParameterModifier.In))
            {
                _body.AddWarning(ErrorCreator.RefForInArgument.CreateOptions(Index + 1), Argument.Syntax);
            }
            bool IsByValue = Argument.Passing == FunctionParameterModifier.None;
            Passing[Position] = IsByValue ? FunctionParameterModifier.None : ParameterPassing;
            Converted[Position] = IsByValue ? _body.Expressions.Convert(Argument.Value,
                Candidate.ParameterTypes[Position], Argument.Syntax) : Argument.Value;
        }
        if (chosen.IsExpanded && RunOrder.Contains(ParameterCount - 1))
        {
            Converted[ParameterCount - 1] = MakeParamsArray(call, Candidate, ParamsElements);
        }
        for (int Position = 0; Position < ParameterCount; Position++)
        {
            if (Converted[Position] == null)
            {
                Converted[Position] = chosen.IsParamsElement(Position)
                    ? MakeParamsArray(call, Candidate, new List<BoundExpression>())
                    : MakeDefaultArgument(call, Candidate, Position);
                RunOrder.Add(Position);
            }
        }

        return new BoundCall(call, Receiver, Function, Candidate.ContainingType, Candidate.TypeArguments,
            Converted.Select(argument => argument!).ToArray(), Passing, RunOrder, Candidate.ReturnType);
    }

    /* The array a "params" parameter given its values one by one is given. */
    private static BoundExpression MakeParamsArray(Statement call, CallCandidate candidate,
        List<BoundExpression> elements)
    {
        return new BoundArrayCreation(call, candidate.ParameterTypes[^1], candidate.ParamsElementType!, elements);
    }

    /* The default value of a parameter given no argument, of the parameter's type as the call sees it: the
     * constant it is, or the default value of the type, or a constant converted to it, as "int? a = 5" has. A
     * default value with a mistake has been reported where it is written. */
    private BoundExpression MakeDefaultArgument(Statement call, CallCandidate candidate, int position)
    {
        _body.Context.BindDefaultValues(candidate.ParameterOwner);
        BoundExpression? Bound = candidate.Parameters[position].BoundDefaultValue;
        SemanticType Type = candidate.ParameterTypes[position];
        if (Bound == null)
        {
            return new BoundBadExpression(call);
        }
        if (Bound.ConstantValue != null)
        {
            return new BoundLiteral(call, Type, Bound.ConstantValue);
        }

        BoundExpression Unconverted = Bound;
        while (Unconverted is BoundConversion Conversion)
        {
            Unconverted = Conversion.Operand;
        }
        if (Unconverted is BoundDefault)
        {
            return new BoundDefault(call, Type, _body.Expressions.GetDefaultConstant(Type));
        }
        return _body.Expressions.Convert(new BoundLiteral(call, Unconverted.Type, Unconverted.ConstantValue!), Type,
            call);
    }

    /* Why no function of the group takes the call's arguments, reported as Roslyn reports it, weighing the reasons
     * in its order: an ambiguity between functions which take them; a function which takes them but cannot be
     * reached from here; type arguments which do not satisfy a function's constraints; arguments which do not fit
     * a function's parameters, each reported; then, of the ways arguments fail to find their parameters, a name
     * given twice, a parameter given nothing, a name given to a parameter an argument already goes to, a name no
     * parameter has, and an argument naming its parameter out of its position, the first of these which a
     * function fails by, as far into the arguments as any does; and failing those, a wrong number of arguments. */
    private void ReportFailure(BoundMethodGroup group,
        NamedFunctionCallStatement call,
        List<CallArgument> arguments,
        CallResolution result)
    {
        if (result.IsAmbiguous)
        {
            _body.AddError(ErrorCreator.CallAmbiguous.CreateOptions(Describe(result.Ambiguous[0].Candidate),
                Describe(result.Ambiguous[1].Candidate)), call);
            return;
        }

        IReadOnlyList<ArgumentMatch> Results = result.Results;
        ArgumentMatch? Unreachable = Results.FirstOrDefault(
            match => match.Failure == CallFailure.StaticInstanceMismatch);
        if (Unreachable != null)
        {
            ReportUnreachable(group, call, Unreachable.Candidate.Function);
            return;
        }
        ArgumentMatch? Unsatisfied = Results.FirstOrDefault(match => match.Failure == CallFailure.ConstraintFailure);
        if (Unsatisfied != null)
        {
            foreach (ErrorCreateOptions Error in Unsatisfied.Candidate.ConstraintErrors)
            {
                _body.AddError(Error, call);
            }
            return;
        }
        ArgumentMatch? BadArguments = Results.FirstOrDefault(match => match.Failure == CallFailure.BadArgument);
        if (BadArguments != null)
        {
            foreach (int Index in BadArguments.BadArguments)
            {
                ReportBadArgument(BadArguments, arguments, Index);
            }
            return;
        }
        ReportUnmatched(group, call, arguments, Results);
    }

    /* A function which takes the arguments, but is an instance function where there is no object for it to run
     * on, or a static one named through a value. */
    private void ReportUnreachable(BoundMethodGroup group, NamedFunctionCallStatement call, PackFunction function)
    {
        string Kind = MemberRelations.GetKindName(function);
        if (MemberRelations.IsStaticMember(function))
        {
            _body.AddError(ErrorCreator.StaticMemberThroughValue.CreateOptions(Kind,
                function.SelfIdentifier.SourceCodeName, MemberRelations.GetHolderDisplayName(function)), call);
        }
        else if (group.IsInInitializer)
        {
            _body.AddError(ErrorCreator.InstanceMemberInInitializer.CreateOptions(MemberRelations.GetKindName(
                _body.Member), MemberRelations.GetDisplayName(_body.Member), Kind,
                MemberRelations.GetQualifiedDisplayName(function)), call);
        }
        else
        {
            _body.AddError(ErrorCreator.InstanceMemberWithoutObject.CreateOptions(Kind,
                MemberRelations.GetQualifiedDisplayName(function)), call);
        }
    }

    /* An argument a function cannot take: one passed otherwise than its parameter is, or one which does not fit
     * its parameter's type. */
    private void ReportBadArgument(ArgumentMatch match, List<CallArgument> arguments, int index)
    {
        CallArgument Argument = arguments[index];
        FunctionParameterModifier TargetPassing = match.GetTargetPassing(index);
        FunctionParameterModifier Effective = OverloadResolver.GetEffectivePassing(Argument.Passing, TargetPassing);
        int Number = index + 1;
        if (Effective != Argument.Passing)
        {
            bool IsByValueParameter = TargetPassing is FunctionParameterModifier.None or FunctionParameterModifier.In;
            _body.AddError(IsByValueParameter
                ? ErrorCreator.CallArgumentPassingNotAllowed.CreateOptions(Number,
                    GetPassingKeyword(Argument.Passing))
                : ErrorCreator.CallArgumentPassingMissing.CreateOptions(Number, GetPassingKeyword(TargetPassing)),
                Argument.Syntax);
            return;
        }
        string Prefix = (Argument.Passing == FunctionParameterModifier.None) ? string.Empty
            : GetPassingKeyword(Argument.Passing) + " ";
        _body.AddError(ErrorCreator.CallArgumentNotConvertible.CreateOptions(Number,
            Prefix + DescribeType(Argument.Value), Prefix + match.GetTargetType(index)), Argument.Syntax);
    }

    /* The first reason, in Roslyn's order, that arguments find no parameters of a function: of the functions
     * failing by each reason, the one failing furthest into the arguments, or the first, as Roslyn keeps them;
     * failing those, the number of arguments. Two functions each missing an argument are reported as the number
     * being wrong, as Roslyn does. */
    private void ReportUnmatched(BoundMethodGroup group,
        NamedFunctionCallStatement call,
        List<CallArgument> arguments,
        IReadOnlyList<ArgumentMatch> results)
    {
        CallFailure[] Priority = new[]
        {
            CallFailure.DuplicateNamedArgument, CallFailure.RequiredParameterMissing,
            CallFailure.NameUsedForPositional, CallFailure.NoCorrespondingNamedParameter,
            CallFailure.NoCorrespondingParameter, CallFailure.BadNonTrailingNamedArgument
        };
        ArgumentMatch?[] Kept = new ArgumentMatch?[Priority.Length];
        bool IsMissingTwice = false;
        foreach (ArgumentMatch Match in results)
        {
            int Rank = Array.IndexOf(Priority, Match.Failure);
            if (Rank < 0)
            {
                continue;
            }
            bool IsFurther = Match.Failure is not (CallFailure.RequiredParameterMissing
                or CallFailure.NoCorrespondingParameter);
            if (Kept[Rank] == null)
            {
                Kept[Rank] = Match;
            }
            else if (IsFurther && (Match.FailingPosition > Kept[Rank]!.FailingPosition))
            {
                Kept[Rank] = Match;
            }
            IsMissingTwice |= (Match.Failure == CallFailure.RequiredParameterMissing)
                && !ReferenceEquals(Kept[Rank], Match);
        }

        ArgumentMatch? First = Kept.FirstOrDefault(match => match != null);
        string Name = group.Name.MemberIdentifier.SourceCodeName;
        switch (First?.Failure)
        {
            case CallFailure.DuplicateNamedArgument:
                _body.AddError(ErrorCreator.CallNamedArgumentRepeated.CreateOptions(
                    arguments[First.FailingPosition].Name!), call);
                return;

            case CallFailure.RequiredParameterMissing when !IsMissingTwice:
                _body.AddError(ErrorCreator.CallArgumentMissing.CreateOptions(
                    First.Candidate.Parameters[First.FailingPosition].SelfIdentifier.SourceCodeName,
                    Describe(First.Candidate)), call);
                return;

            case CallFailure.NameUsedForPositional:
                _body.AddError(ErrorCreator.CallNamedArgumentGivenByPosition.CreateOptions(
                    arguments[First.FailingPosition].Name!), call);
                return;

            case CallFailure.NoCorrespondingNamedParameter:
                _body.AddError(ErrorCreator.CallParameterNameNotFound.CreateOptions(Name,
                    arguments[First.FailingPosition].Name!), call);
                return;

            case CallFailure.BadNonTrailingNamedArgument:
                _body.AddError(ErrorCreator.CallNamedArgumentOutOfPosition.CreateOptions(
                    arguments[First.FailingPosition].Name!), call);
                return;

            default:
                _body.AddError(ErrorCreator.CallArgumentCount.CreateOptions(Name, arguments.Count), call);
                return;
        }
    }

    /* What a call's name stands for which no call can be made to, reported as C# reports it: a type, a namespace,
     * an enum's constant, a field or a property, or a value of a type which is no delegate type. A value of a
     * delegate type is called by a later step. */
    private BoundExpression ReportNotCallable(BoundExpression callee, NamedFunctionCallStatement call,
        BoundExpression[] parts)
    {
        bool IsDelegate = callee.Type is DeclaredType { Declaration: PackDelegate };
        if (IsDelegate && (callee is BoundLocal or BoundParameter or BoundFieldAccess or BoundPropertyAccess))
        {
            return new BoundNotYetSupported(call);
        }

        ErrorCreateOptions Error = callee switch
        {
            BoundTypeExpression { Type: GenericParameterType Parameter }
                => ErrorCreator.TypeUsedAsValue.CreateOptions(Parameter.ToString(), KGVL.NAME_GENERIC_PARAMETER),
            BoundTypeExpression { Type: DeclaredType Type } => ErrorCreator.NotCallable.CreateOptions(
                MemberRelations.GetKindName(Type.Declaration), Type.ToString()),
            BoundNameSpaceExpression NameSpace => ErrorCreator.NameSpaceCalled.CreateOptions(NameSpace.Name),
            BoundEnumConstant Constant => ErrorCreator.NotCallable.CreateOptions(KGVL.NAME_ENUM_CONSTANT,
                Constant.Constant.Name),
            BoundFieldAccess Field => ErrorCreator.NotCallable.CreateOptions(KGVL.NAME_FIELD,
                MemberRelations.GetQualifiedDisplayName(Field.Field)),
            BoundPropertyAccess Property => ErrorCreator.NotCallable.CreateOptions(KGVL.NAME_PROPERTY,
                MemberRelations.GetQualifiedDisplayName(Property.Property)),
            BoundLocal Local => ErrorCreator.ValueNotCallable.CreateOptions(KGVL.NAME_LOCAL, Local.Local.Name,
                DescribeType(Local)),
            BoundParameter Parameter => ErrorCreator.ValueNotCallable.CreateOptions(KGVL.NAME_PARAMETER,
                Parameter.Parameter.SelfIdentifier.SourceCodeName, DescribeType(Parameter)),
            _ => ErrorCreator.ValueNotCallable.CreateOptions(KGVL.NAME_VALUE, call.FunctionName.SourceCodeName,
                DescribeType(callee))
        };
        _body.AddError(Error, call);
        return new BoundBadExpression(call, parts);
    }

    /* A function as messages name it, with the types it takes as the call sees them. */
    private static string Describe(CallCandidate candidate)
    {
        return MemberRelations.GetQualifiedDisplayName(candidate.Function) + KGVL.OPEN_PARENTHESIS
            + string.Join(KGVL.COMMA + " ", candidate.ParameterTypes.Select(type => type.ToString()))
            + KGVL.CLOSE_PARENTHESIS;
    }

    /* A function with the type arguments written for it, as constraint messages name it. */
    private static string DescribeWithTypeArguments(PackFunction function, SemanticType[] typeArguments)
    {
        return MemberRelations.GetQualifiedDisplayName(function) + KGVL.GENERIC_TYPE_START
            + string.Join(KGVL.COMMA + " ", typeArguments.Select(type => type.ToString())) + KGVL.GENERIC_TYPE_END;
    }

    /* A value's type as messages name it, or what it is when it has none. */
    private static string DescribeType(BoundExpression value)
    {
        return value.Type?.ToString()
            ?? ((value.ConstantValue?.Kind == ConstantValueKind.Null) ? KGVL.KEYWORD_NULL : KGVL.KEYWORD_DEFAULT);
    }

    private static string GetPassingKeyword(FunctionParameterModifier passing)
    {
        return passing switch
        {
            FunctionParameterModifier.Ref => KGVL.KEYWORD_REF,
            FunctionParameterModifier.Out => KGVL.KEYWORD_OUT,
            FunctionParameterModifier.In => KGVL.KEYWORD_IN,
            _ => throw new ArgumentException($"\"{passing}\" is no way of passing a variable.", nameof(passing))
        };
    }
}
