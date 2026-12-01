using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* How a call's arguments go to a candidate's parameters in one of its forms: the normal one, or, for a function
 * with a "params" parameter, the expanded one, where that parameter takes the values left over one by one. For
 * each argument, the position of the parameter it goes to, or -1 for none; and the first reason the candidate
 * cannot take the arguments, if it cannot, with the argument the reason is about, or for a parameter given no
 * argument, that parameter, and for arguments which do not fit, each of them. */
internal sealed record ArgumentMatch(
    CallCandidate Candidate,
    bool IsExpanded,
    CallFailure Failure,
    int FailingPosition,
    IReadOnlyList<int> ParameterPositions,
    IReadOnlyList<int> BadArguments)
{
    // Internal fields.
    internal bool IsApplicable => Failure == CallFailure.None;

    /* Whether a parameter is given no argument, so that its default value is used. The "params" parameter of the
     * expanded form is given an array, empty or not, and so always counts as given one. */
    internal bool IsDefaultUsed => Enumerable.Range(0, Candidate.Parameters.Count).Any(
        position => !IsGivenArgument(position));

    /* How many parameters the call fills, as C# counts them to compare two candidates: in the expanded form,
     * the parameters before the "params" one and each value it is given, and in the normal form every parameter,
     * the ones left to their default values included. */
    internal int FilledParameterCount => IsExpanded
        ? (Candidate.Parameters.Count - 1) + ParameterPositions.Count(
            position => position == Candidate.Parameters.Count - 1)
        : Candidate.Parameters.Count;


    // Internal methods.
    /* The type an argument converts to: its parameter's, or in the expanded form, for a value the "params"
     * parameter takes, the array's element type. */
    internal SemanticType GetTargetType(int argument)
    {
        int Position = ParameterPositions[argument];
        return IsParamsElement(Position) ? Candidate.ParamsElementType! : Candidate.ParameterTypes[Position];
    }

    /* How an argument's parameter is passed: by value, or "ref", "out" or "in". */
    internal FunctionParameterModifier GetTargetPassing(int argument)
    {
        int Position = ParameterPositions[argument];
        return IsParamsElement(Position) ? FunctionParameterModifier.None : Candidate.GetPassing(Position);
    }

    internal bool IsGivenArgument(int parameter)
    {
        return (IsExpanded && (parameter == Candidate.Parameters.Count - 1))
            || ParameterPositions.Contains(parameter);
    }

    internal bool IsParamsElement(int parameter)
    {
        return IsExpanded && (parameter == Candidate.Parameters.Count - 1);
    }
}
