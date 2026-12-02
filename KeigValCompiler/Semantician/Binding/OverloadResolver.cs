using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* C#'s overload resolution (§12.6.4) among candidates whose parameter types are known: the applicable candidates
 * are those every argument converts to implicitly, and the best is the one better than every other, by C#'s
 * better function member and better conversion rules, with one rule of KGVL's added: an integer type is a better
 * conversion target than decimal, since int does not convert to decimal implicitly, which C#'s own rules count on
 * to prefer int + int for byte + byte.
 *
 * Operators take their operands by value, in their order, and two operators which both have a priority, and not the
 * same one, are decided by it before their conversions are, as Roslyn decides between the operators C# gives enums
 * for subtraction. Calls go further, as C#'s compiler does: arguments find their parameters by position or by name
 * (ArgumentMatcher), a candidate with a "params" parameter is tried in its expanded form when its normal one does not
 * apply, and an argument passed "ref", "out" or "in" has to be passed as its parameter is and be of its very type.
 * Of the candidates which take the arguments, those declared in a type another's derives from are set aside, then,
 * in Roslyn's order, those the call cannot reach, an instance function where there is no object or a static one
 * through a value, and those whose type arguments do not satisfy their constraints. When the conversions do not
 * decide between two, Roslyn's rules do: the numbers of parameters each fills, when those differ or the parameters'
 * types do, and otherwise C#'s tie-breakers, a function which is not generic, one applying in its normal form, one
 * with more parameters, one whose parameter types are more specific, and one taking by value what the other takes
 * "in". */
internal sealed class OverloadResolver
{
    // Private fields.
    private readonly ConversionClassifier _conversions;
    private readonly TypeHierarchy _hierarchy;


    // Constructors.
    internal OverloadResolver(ConversionClassifier conversions, TypeHierarchy hierarchy)
    {
        _conversions = conversions ?? throw new ArgumentNullException(nameof(conversions));
        _hierarchy = hierarchy ?? throw new ArgumentNullException(nameof(hierarchy));
    }


    // Internal static methods.
    /* How a parameter takes an argument passed as written: as written, when it is passed by value or with "ref"
     * to an "in" parameter, and as the parameter is otherwise. */
    internal static FunctionParameterModifier GetEffectivePassing(FunctionParameterModifier argumentPassing,
        FunctionParameterModifier parameterPassing)
    {
        bool IsToIn = parameterPassing == FunctionParameterModifier.In;
        return (IsToIn && (argumentPassing is FunctionParameterModifier.None or FunctionParameterModifier.Ref))
            ? argumentPassing : parameterPassing;
    }


    // Internal methods.
    /* The candidates every argument converts to implicitly, and the best of them, or none when no single one is
     * better than all the others, which is then ambiguous when more than one applies. A candidate's priority is
     * null when it has none. */
    internal OverloadResult<T> Resolve<T>(IReadOnlyList<T> candidates,
        Func<T, IReadOnlyList<SemanticType>> getParameterTypes,
        Func<T, int?> getPriority,
        IReadOnlyList<BoundExpression> arguments) where T : class
    {
        ArgumentNullException.ThrowIfNull(candidates, nameof(candidates));
        ArgumentNullException.ThrowIfNull(getParameterTypes, nameof(getParameterTypes));
        ArgumentNullException.ThrowIfNull(getPriority, nameof(getPriority));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));

        List<T> Applicable = candidates.Where(candidate => IsApplicable(getParameterTypes(candidate), arguments))
            .ToList();
        T? Best = Applicable.FirstOrDefault(candidate => Applicable.All(other => ReferenceEquals(other, candidate)
            || IsBetterCandidate(candidate, other, getParameterTypes, getPriority, arguments)));
        return new(Best, Applicable);
    }

    /* The function a call is to, among the candidates its name found, and for each the form kept for it and why it
     * cannot take the arguments, if it cannot: its normal form, or when that does not apply and the candidate has a
     * "params" parameter, its expanded form, if that applies, or if it fails in a way which explains the call
     * better, as Roslyn prefers it. Of the candidates which take the arguments, those declared in a type another's
     * derives from are set aside, then those isReachable rejects, as static or instance functions the call cannot
     * reach, then those whose type arguments do not satisfy their constraints, each only if no earlier rule set it
     * aside, as Roslyn does; the best is the one better than every other left. When there is none, the ambiguity
     * is between the first two which no other is better than, or when only one is, between it and the first which
     * it is not better than, as Roslyn names them. */
    internal CallResolution ResolveCall(IReadOnlyList<CallCandidate> candidates,
        IReadOnlyList<CallArgument> arguments,
        Func<CallCandidate, bool> isReachable)
    {
        ArgumentNullException.ThrowIfNull(candidates, nameof(candidates));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));
        ArgumentNullException.ThrowIfNull(isReachable, nameof(isReachable));

        List<ArgumentMatch> Results = new();
        foreach (CallCandidate Candidate in candidates)
        {
            ArgumentMatch Normal = CheckArguments(ArgumentMatcher.Match(Candidate, arguments, false), arguments);
            if (Normal.IsApplicable || !Candidate.HasParamsArray)
            {
                Results.Add(Normal);
                continue;
            }
            ArgumentMatch Expanded = CheckArguments(ArgumentMatcher.Match(Candidate, arguments, true), arguments);
            Results.Add(IsExpandedFormPreferred(Normal, Expanded) ? Expanded : Normal);
        }

        Results = RemoveLessDerived(Results);
        Results = Results.Select(result => (result.IsApplicable && !isReachable(result.Candidate))
            ? result with { Failure = CallFailure.StaticInstanceMismatch } : result).ToList();
        Results = Results.Select(result => (result.IsApplicable && (result.Candidate.ConstraintErrors.Count > 0))
            ? result with { Failure = CallFailure.ConstraintFailure } : result).ToList();

        List<ArgumentMatch> Applicable = Results.Where(result => result.IsApplicable).ToList();
        ArgumentMatch? Best = Applicable.FirstOrDefault(candidate => Applicable.All(
            other => ReferenceEquals(other, candidate) || IsBetterCall(candidate, other, arguments)));
        if ((Best != null) || (Applicable.Count < 2))
        {
            return new(Best, Results, Array.Empty<ArgumentMatch>());
        }

        List<ArgumentMatch> Undominated = Applicable.Where(candidate => !Applicable.Any(
            other => !ReferenceEquals(other, candidate) && IsBetterCall(other, candidate, arguments))).ToList();
        List<ArgumentMatch> Ambiguous = Undominated.Count switch
        {
            0 => Applicable,
            1 => Applicable.Where(candidate => ReferenceEquals(candidate, Undominated[0])
                || !IsBetterCall(Undominated[0], candidate, arguments)).ToList(),
            _ => Undominated
        };
        return new(null, Results, Ambiguous);
    }

    /* Whether one type is a better target for a conversion than another, as C# says (§12.6.4.7): when it converts
     * to the other implicitly and not the other way, or when it is a signed integer type and the other an unsigned
     * one, or, KGVL's own, when it is an integer type and the other decimal; Nullables of them alike. */
    internal bool IsBetterConversionTarget(SemanticType first, SemanticType second)
    {
        ArgumentNullException.ThrowIfNull(first, nameof(first));
        ArgumentNullException.ThrowIfNull(second, nameof(second));

        bool IsFirstToSecond = _conversions.ClassifyStandardImplicit(first, second).DoesExist;
        bool IsSecondToFirst = _conversions.ClassifyStandardImplicit(second, first).DoesExist;
        if (IsFirstToSecond != IsSecondToFirst)
        {
            return IsFirstToSecond;
        }

        LibraryType? First = NumericTypes.GetLibraryType(_conversions.GetNullableUnderlying(first) ?? first);
        LibraryType? Second = NumericTypes.GetLibraryType(_conversions.GetNullableUnderlying(second) ?? second);
        IntegerFacts? FirstFacts = (First == null) ? null : IntegerFacts.Of(First);
        IntegerFacts? SecondFacts = (Second == null) ? null : IntegerFacts.Of(Second);
        if ((FirstFacts != null) && (SecondFacts != null))
        {
            return FirstFacts.IsSigned && !SecondFacts.IsSigned;
        }
        return (FirstFacts != null) && (Second == LibraryTypes.Decimal);
    }


    // Private static methods.
    /* Whether a candidate's expanded form explains a call it does not apply to better than its normal form does,
     * as Roslyn decides it: when the normal form has too few or too many arguments and the expanded form fails for
     * a reason of its own, or when both have arguments which do not fit, the normal form's including the one
     * given to the "params" parameter. */
    private static bool IsExpandedFormPreferred(ArgumentMatch normal, ArgumentMatch expanded)
    {
        if (expanded.IsApplicable)
        {
            return true;
        }
        bool IsNormalCountWrong = normal.Failure is CallFailure.RequiredParameterMissing
            or CallFailure.NoCorrespondingParameter;
        if (IsNormalCountWrong)
        {
            return expanded.Failure is CallFailure.BadArgument or CallFailure.NameUsedForPositional
                or CallFailure.NoCorrespondingNamedParameter or CallFailure.BadNonTrailingNamedArgument
                or CallFailure.DuplicateNamedArgument;
        }
        int ParamsPosition = normal.Candidate.Parameters.Count - 1;
        return (normal.Failure == CallFailure.BadArgument) && (expanded.Failure == CallFailure.BadArgument)
            && normal.BadArguments.Any(argument => normal.ParameterPositions[argument] == ParamsPosition);
    }

    /* Whether the first candidate takes by value an argument the second takes "in", and the second none the first
     * takes "in". */
    private static bool IsBetterByValue(ArgumentMatch first, ArgumentMatch second,
        IReadOnlyList<CallArgument> arguments)
    {
        bool IsFirstByValue = false;
        bool IsSecondByValue = false;
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            if (arguments[Index].Passing != FunctionParameterModifier.None)
            {
                continue;
            }
            FunctionParameterModifier FirstPassing = first.GetTargetPassing(Index);
            FunctionParameterModifier SecondPassing = second.GetTargetPassing(Index);
            IsFirstByValue |= (FirstPassing == FunctionParameterModifier.None)
                && (SecondPassing == FunctionParameterModifier.In);
            IsSecondByValue |= (SecondPassing == FunctionParameterModifier.None)
                && (FirstPassing == FunctionParameterModifier.In);
        }
        return IsFirstByValue && !IsSecondByValue;
    }

    /* The type an argument converts to as the candidate's declaration writes it, before type arguments are given:
     * its parameter's, or in the expanded form, the array's element type. */
    private static SemanticType GetDeclaredTargetType(ArgumentMatch match, int argument)
    {
        int Position = match.ParameterPositions[argument];
        SemanticType Declared = match.Candidate.DeclaredParameterTypes[Position];
        if (match.IsParamsElement(Position) && (Declared is DeclaredType { TypeArguments.Count: 1 } Array))
        {
            return Array.TypeArguments[0];
        }
        return Declared;
    }

    /* Which of two types is more specific, as C# says (§12.6.4.3): 1 for the first, -1 for the second, 0 for
     * neither. A generic parameter is less specific than any other type, and of two types made from one declaration,
     * the one with a more specific type argument, and none less specific, is more specific. */
    private static int CompareSpecificity(SemanticType first, SemanticType second)
    {
        bool IsFirstParameter = first is GenericParameterType;
        bool IsSecondParameter = second is GenericParameterType;
        if (IsFirstParameter != IsSecondParameter)
        {
            return IsSecondParameter ? 1 : -1;
        }
        if ((first is not DeclaredType FirstDeclared) || (second is not DeclaredType SecondDeclared)
            || !ReferenceEquals(FirstDeclared.Declaration, SecondDeclared.Declaration))
        {
            return 0;
        }

        int Result = 0;
        foreach ((SemanticType FirstArgument, SemanticType SecondArgument) in GetAllTypeArguments(FirstDeclared)
            .Zip(GetAllTypeArguments(SecondDeclared)))
        {
            int Compared = CompareSpecificity(FirstArgument, SecondArgument);
            if ((Compared != 0) && (Result != 0) && (Compared != Result))
            {
                return 0;
            }
            Result = (Compared != 0) ? Compared : Result;
        }
        return Result;
    }

    /* A type's type arguments, and those of each type around it. */
    private static IEnumerable<SemanticType> GetAllTypeArguments(DeclaredType type)
    {
        IEnumerable<SemanticType> Arguments = type.TypeArguments;
        return (type.ContainingType == null) ? Arguments
            : GetAllTypeArguments(type.ContainingType).Concat(Arguments);
    }


    // Private methods.
    private bool IsApplicable(IReadOnlyList<SemanticType> parameterTypes, IReadOnlyList<BoundExpression> arguments)
    {
        if (parameterTypes.Count != arguments.Count)
        {
            return false;
        }
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            if (!_conversions.ClassifyImplicit(arguments[Index], parameterTypes[Index]).DoesExist)
            {
                return false;
            }
        }
        return true;
    }

    /* Whether one candidate is better than another: by their priorities, when both have one and they differ, the
     * lower being better, and otherwise as C#'s better function member says. */
    private bool IsBetterCandidate<T>(T first,
        T second,
        Func<T, IReadOnlyList<SemanticType>> getParameterTypes,
        Func<T, int?> getPriority,
        IReadOnlyList<BoundExpression> arguments) where T : class
    {
        int? FirstPriority = getPriority(first);
        int? SecondPriority = getPriority(second);
        if ((FirstPriority != null) && (SecondPriority != null) && (FirstPriority != SecondPriority))
        {
            return FirstPriority < SecondPriority;
        }
        return IsBetter(getParameterTypes(first), getParameterTypes(second), arguments);
    }

    /* C#'s better function member: no argument's conversion to the first's parameter worse than to the second's,
     * and at least one better. */
    private bool IsBetter(IReadOnlyList<SemanticType> first, IReadOnlyList<SemanticType> second,
        IReadOnlyList<BoundExpression> arguments)
    {
        bool IsAnyBetter = false;
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            if (IsBetterConversion(arguments[Index], second[Index], first[Index]))
            {
                return false;
            }
            IsAnyBetter |= IsBetterConversion(arguments[Index], first[Index], second[Index]);
        }
        return IsAnyBetter;
    }

    /* Whether a candidate's form, whose arguments found their parameters, can take them: each argument passed as
     * its parameter is and fitting it. Its constraints are checked afterwards, as Roslyn checks them. */
    private ArgumentMatch CheckArguments(ArgumentMatch match, IReadOnlyList<CallArgument> arguments)
    {
        if (!match.IsApplicable)
        {
            return match;
        }

        int[] Bad = Enumerable.Range(0, arguments.Count).Where(index => !IsArgumentApplicable(arguments[index],
            match.GetTargetType(index), match.GetTargetPassing(index))).ToArray();
        return (Bad.Length == 0) ? match
            : match with { Failure = CallFailure.BadArgument, FailingPosition = Bad[0], BadArguments = Bad };
    }

    /* Whether an argument can be given to a parameter: passed as the parameter is, though a value may be given
     * to an "in" parameter without "in", which then gets a copy, and since C# 12, with "ref"; then, passed by
     * value, converting to the parameter's type implicitly, and passed otherwise, being of its very type. */
    private bool IsArgumentApplicable(CallArgument argument, SemanticType target,
        FunctionParameterModifier targetPassing)
    {
        if (GetEffectivePassing(argument.Passing, targetPassing) != argument.Passing)
        {
            return false;
        }
        if (argument.Passing == FunctionParameterModifier.None)
        {
            return IsImplicitlyConvertible(argument.Value, target);
        }
        return (argument.Value.Type != null) && argument.Value.Type.Equals(target);
    }

    /* Whether a value converts to a type implicitly, a throw converting to every type. */
    private bool IsImplicitlyConvertible(BoundExpression value, SemanticType target)
    {
        return (value is BoundThrowExpression) || _conversions.ClassifyImplicit(value, target).DoesExist;
    }

    /* C#'s rule for calls (§12.8.10.2): of the candidates which apply, one declared in a type another's derives
     * from is set aside, and when one is declared in a class other than object, so is every one an interface
     * declares. */
    private List<ArgumentMatch> RemoveLessDerived(List<ArgumentMatch> results)
    {
        DeclaredType? ObjectType = _hierarchy.GetObjectType();
        List<DeclaredType> Holders = results.Where(result => result.IsApplicable)
            .Select(result => result.Candidate.ContainingType).OfType<DeclaredType>().ToList();
        bool IsClassHolder = Holders.Any(holder => (holder.Declaration is PackClass)
            && !holder.Equals(ObjectType));
        return results.Select(result =>
        {
            DeclaredType? Holder = result.Candidate.ContainingType;
            bool IsLessDerived = result.IsApplicable && (Holder != null)
                && (Holders.Any(other => !other.Equals(Holder) && _hierarchy.IsSameOrDerived(other, Holder))
                    || (IsClassHolder && (Holder.Declaration is PackInterface)));
            return IsLessDerived ? result with { Failure = CallFailure.LessDerived } : result;
        }).ToList();
    }

    /* C#'s better function member for calls, as Roslyn decides it: no argument's conversion worse and at least one
     * better. When the conversions do not decide, because none is better or each is better for some argument, and
     * the arguments do not all go to parameters of the same types, or the two fill different numbers of parameters
     * (FilledParameterCount), one applying in its normal form is better than one applying only in its expanded
     * form, then, when the numbers differ, the one filling as many parameters as there are arguments, then the one
     * taking by value an argument the other takes "in". Otherwise C#'s tie-breakers decide. An argument passed by
     * reference has its parameter's very type, and makes neither better. */
    private bool IsBetterCall(ArgumentMatch first, ArgumentMatch second, IReadOnlyList<CallArgument> arguments)
    {
        bool IsAnyBetter = false;
        bool IsAnyWorse = false;
        bool IsAllSame = true;
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            SemanticType FirstType = first.GetTargetType(Index);
            SemanticType SecondType = second.GetTargetType(Index);
            IsAllSame &= FirstType.Equals(SecondType);
            if (arguments[Index].Passing != FunctionParameterModifier.None)
            {
                continue;
            }
            IsAnyWorse |= IsBetterConversion(arguments[Index].Value, SecondType, FirstType);
            IsAnyBetter |= IsBetterConversion(arguments[Index].Value, FirstType, SecondType);
        }
        if (IsAnyBetter != IsAnyWorse)
        {
            return IsAnyBetter;
        }

        int FirstFilled = first.FilledParameterCount;
        int SecondFilled = second.FilledParameterCount;
        if (IsAllSame && (FirstFilled == SecondFilled))
        {
            return IsBetterByTieBreakers(first, second, arguments);
        }
        if (FirstFilled != SecondFilled)
        {
            if (first.IsExpanded != second.IsExpanded)
            {
                return !first.IsExpanded;
            }
            if ((FirstFilled == arguments.Count) || (SecondFilled == arguments.Count))
            {
                return FirstFilled == arguments.Count;
            }
        }
        return IsBetterByValue(first, second, arguments);
    }

    /* C#'s tie-breakers between two candidates taking the arguments as parameters of the same types and filling as
     * many parameters, in order: one which is not generic over one which is, one applying in its normal form over
     * one applying only in its expanded form, of two in their expanded forms the one declaring more parameters, one
     * given an argument for every parameter over one which is not, a form expanded counting as given them all, as
     * Roslyn has it, one whose parameter types are more specific, and one taking by value an argument the other
     * takes "in". */
    private bool IsBetterByTieBreakers(ArgumentMatch first, ArgumentMatch second,
        IReadOnlyList<CallArgument> arguments)
    {
        if (first.Candidate.IsGeneric != second.Candidate.IsGeneric)
        {
            return !first.Candidate.IsGeneric;
        }
        if (first.IsExpanded != second.IsExpanded)
        {
            return !first.IsExpanded;
        }
        if (first.IsExpanded && (first.Candidate.Parameters.Count != second.Candidate.Parameters.Count))
        {
            return first.Candidate.Parameters.Count > second.Candidate.Parameters.Count;
        }
        bool IsFirstGivenAll = first.IsExpanded || (first.Candidate.Parameters.Count == arguments.Count);
        bool IsSecondGivenAll = second.IsExpanded || (second.Candidate.Parameters.Count == arguments.Count);
        if (IsFirstGivenAll != IsSecondGivenAll)
        {
            return IsFirstGivenAll;
        }

        int Specificity = 0;
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            int Compared = CompareSpecificity(GetDeclaredTargetType(first, Index),
                GetDeclaredTargetType(second, Index));
            if ((Compared != 0) && (Specificity != 0) && (Compared != Specificity))
            {
                Specificity = 0;
                break;
            }
            Specificity = (Compared != 0) ? Compared : Specificity;
        }
        if (Specificity != 0)
        {
            return Specificity > 0;
        }
        return IsBetterByValue(first, second, arguments);
    }

    /* C#'s better conversion from an expression (§12.6.4.5), with C# 10's rule for interpolated string handlers
     * first: for an interpolated string which is not a constant, the conversion making a TextComponent of it part by
     * part rather than any other; then to a type it already has, rather than to one it does not, and failing that,
     * to the better conversion target. A constant interpolated string is a string like any other. */
    private bool IsBetterConversion(BoundExpression argument, SemanticType first, SemanticType second)
    {
        if (first.Equals(second))
        {
            return false;
        }
        if ((argument.ConstantValue == null) && ConversionClassifier.IsInterpolatedString(argument))
        {
            bool IsFirstInterpolated = _conversions.ClassifyImplicit(argument, first).Kind
                == ConversionKind.InterpolatedString;
            bool IsSecondInterpolated = _conversions.ClassifyImplicit(argument, second).Kind
                == ConversionKind.InterpolatedString;
            if (IsFirstInterpolated != IsSecondInterpolated)
            {
                return IsFirstInterpolated;
            }
        }
        bool IsFirstExact = first.Equals(argument.Type);
        bool IsSecondExact = second.Equals(argument.Type);
        if (IsFirstExact != IsSecondExact)
        {
            return IsFirstExact;
        }
        return IsBetterConversionTarget(first, second);
    }
}
