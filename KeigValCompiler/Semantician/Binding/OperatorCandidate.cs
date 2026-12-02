using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* An operator overload resolution can choose: one a type declares, which is the method, or one the language
 * gives enums, delegates and reference types, which nothing declares; or the lifted form of either, which takes and
 * gives the Nullables of the value types the operator is between. Its parameter types are what the operands are
 * converted to. */
internal sealed record OperatorCandidate(
    OverloadableOperator Operator,
    OperatorSource Source,
    PackFunction? Method,
    IReadOnlyList<SemanticType> ParameterTypes,
    SemanticType ReturnType,
    bool IsLifted)
{
    // Internal fields.
    /* For the operators C# gives enums for subtraction, the priority Roslyn gives each, which decides between two
     * of them before their conversions do, the lower being better; null for every other operator. */
    internal int? Priority { get; init; } = null;
}
