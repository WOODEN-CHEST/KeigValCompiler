using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* A function a call could be to, as the call sees it: the types of its parameters and what it returns are read
 * through the type holding it, as seen where it is named, and with the type arguments written for its own generic
 * parameters. Its parameters' names and default values are those of the nearest override, from the type of what
 * it is called on, as in C#, which is the parameters' owner, held by the type the call sees as ParameterOwnerType.
 * What its type arguments do not satisfy of its generic parameters' constraints is kept, for the call to report if
 * it chooses no other function. */
internal sealed record CallCandidate(
    PackFunction Function,
    DeclaredType? ContainingType,
    IReadOnlyList<SemanticType> TypeArguments,
    PackFunction ParameterOwner,
    DeclaredType? ParameterOwnerType,
    IReadOnlyList<FunctionParameter> Parameters,
    IReadOnlyList<SemanticType> ParameterTypes,
    IReadOnlyList<SemanticType> DeclaredParameterTypes,
    SemanticType ReturnType,
    IReadOnlyList<ErrorCreateOptions> ConstraintErrors,
    SemanticType? ParamsElementType)
{
    // Internal fields.
    /* Whether the last parameter is a "params" one, whose values a call may give one by one. */
    internal bool HasParamsArray => ParamsElementType != null;

    internal bool IsGeneric => Function.GenericParameters.Count > 0;


    // Internal methods.
    /* How a parameter is passed: by value, or "ref", "out" or "in". A "params" parameter is passed by value. */
    internal FunctionParameterModifier GetPassing(int position)
    {
        return Parameters[position].Modifiers & (FunctionParameterModifier.Ref | FunctionParameterModifier.Out
            | FunctionParameterModifier.In);
    }

    /* Whether a call can leave a parameter out, which it can when the parameter has a default value. */
    internal bool IsOptional(int position)
    {
        return Parameters[position].DefaultValue != null;
    }
}
