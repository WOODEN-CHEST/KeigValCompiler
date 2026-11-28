using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* A result which replaces an operation's general one where its condition holds, such as NaN for a NaN
 * operand. */
internal sealed record DecimalSpecialResult(ProviderPredicate Condition, IntProvider Mantissa,
    IntProvider Exponent);
