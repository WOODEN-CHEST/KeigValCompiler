using KeigValCompiler.Semantician.Member;

namespace KeigValCompiler.Semantician.Binding;

/* Finds the parameter each argument of a call goes to, as C# does (§12.6.2.2), in a candidate's normal form or its
 * expanded one. An argument written without a name goes to the parameter at its own position, or, in the expanded
 * form, past the other parameters, to the "params" one; one written with a name goes to the parameter of that name,
 * wherever it is. As in C#'s compiler, an argument without a name which follows one naming a parameter out of its
 * position, or naming the "params" parameter, goes to none.
 *
 * When the arguments do not fit, the reason found first is the one kept, in the order Roslyn checks them: an
 * argument naming a parameter out of its position followed by one without a name, an argument going to no
 * parameter, an argument naming a parameter an earlier one goes to by its position, a parameter with no default
 * value given no argument, and two arguments naming one parameter. In the expanded form the "params" parameter
 * always counts as given its values. */
internal static class ArgumentMatcher
{
    // Static fields.
    private const int NONE = -1;


    // Internal static methods.
    internal static ArgumentMatch Match(CallCandidate candidate, IReadOnlyList<CallArgument> arguments,
        bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(candidate, nameof(candidate));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));

        int ParameterCount = candidate.Parameters.Count;
        int[] Positions = new int[arguments.Count];
        int? Unmatched = null;
        bool IsUnmatchedNamed = false;
        bool HasNamedParams = false;
        bool HasOutOfPosition = false;
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            string? Name = arguments[Index].Name;
            int Position = NONE;
            if (Name == null)
            {
                if (!HasNamedParams && !HasOutOfPosition)
                {
                    Position = (Index < ParameterCount) ? Index : (isExpanded ? ParameterCount - 1 : NONE);
                }
            }
            else
            {
                Position = FindParameter(candidate, Name);
                HasNamedParams |= (Position != NONE) && candidate.HasParamsArray
                    && (Position == ParameterCount - 1);
                HasOutOfPosition |= (Position != NONE) && (Position != Index);
            }

            Positions[Index] = Position;
            if ((Position == NONE) && (Unmatched == null))
            {
                Unmatched = Index;
                IsUnmatchedNamed = Name != null;
            }
        }

        int? BadNonTrailing = FindBadNonTrailingNamedArgument(arguments, Positions);
        if (BadNonTrailing != null)
        {
            return Fail(candidate, isExpanded, CallFailure.BadNonTrailingNamedArgument, BadNonTrailing.Value,
                Positions);
        }
        if (Unmatched != null)
        {
            return Fail(candidate, isExpanded, IsUnmatchedNamed ? CallFailure.NoCorrespondingNamedParameter
                : CallFailure.NoCorrespondingParameter, Unmatched.Value, Positions);
        }

        int? NameUsedForPositional = FindNameUsedForPositional(arguments, Positions);
        if (NameUsedForPositional != null)
        {
            return Fail(candidate, isExpanded, CallFailure.NameUsedForPositional, NameUsedForPositional.Value,
                Positions);
        }

        int RequiredCount = isExpanded ? ParameterCount - 1 : ParameterCount;
        for (int Parameter = 0; Parameter < RequiredCount; Parameter++)
        {
            if (!candidate.IsOptional(Parameter) && !Positions.Contains(Parameter))
            {
                return Fail(candidate, isExpanded, CallFailure.RequiredParameterMissing, Parameter, Positions);
            }
        }

        int? Duplicate = FindDuplicateNamedArgument(arguments);
        if (Duplicate != null)
        {
            return Fail(candidate, isExpanded, CallFailure.DuplicateNamedArgument, Duplicate.Value, Positions);
        }
        return new(candidate, isExpanded, CallFailure.None, NONE, Positions, Array.Empty<int>());
    }


    // Private static methods.
    private static int FindParameter(CallCandidate candidate, string name)
    {
        for (int Position = 0; Position < candidate.Parameters.Count; Position++)
        {
            if (candidate.Parameters[Position].SelfIdentifier.SourceCodeName == name)
            {
                return Position;
            }
        }
        return NONE;
    }

    /* The first argument naming a parameter out of its own position, when an argument without a name follows
     * it. */
    private static int? FindBadNonTrailingNamedArgument(IReadOnlyList<CallArgument> arguments, int[] positions)
    {
        int Found = Enumerable.Range(0, arguments.Count).FirstOrDefault(index => (arguments[index].Name != null)
            && (positions[index] != NONE) && (positions[index] != index), NONE);
        if (Found == NONE)
        {
            return null;
        }
        return arguments.Skip(Found + 1).Any(argument => argument.Name == null) ? Found : null;
    }

    /* The first argument naming a parameter which an argument before it, written without a name, goes to. */
    private static int? FindNameUsedForPositional(IReadOnlyList<CallArgument> arguments, int[] positions)
    {
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            if (arguments[Index].Name == null)
            {
                continue;
            }
            for (int Earlier = 0; Earlier < Index; Earlier++)
            {
                if ((arguments[Earlier].Name == null) && (positions[Earlier] == positions[Index]))
                {
                    return Index;
                }
            }
        }
        return null;
    }

    /* The first argument naming a parameter an argument before it names too. */
    private static int? FindDuplicateNamedArgument(IReadOnlyList<CallArgument> arguments)
    {
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            string? Name = arguments[Index].Name;
            if ((Name != null) && arguments.Take(Index).Any(earlier => earlier.Name == Name))
            {
                return Index;
            }
        }
        return null;
    }

    private static ArgumentMatch Fail(CallCandidate candidate,
        bool isExpanded,
        CallFailure failure,
        int failingPosition,
        int[] positions)
    {
        return new(candidate, isExpanded, failure, failingPosition, positions, Array.Empty<int>());
    }
}
