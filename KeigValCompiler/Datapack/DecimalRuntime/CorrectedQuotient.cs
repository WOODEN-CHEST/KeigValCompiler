using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* A quotient of two mantissas as DecimalBlocks.BuildCorrectedQuotient builds it: Quotient, floor(numerator * 10^p
 * / divisor), of nine digits, p being 8 where IsNumeratorLarger holds and 9 where it does not, and Thousandths, in
 * thousandths of its last digit, what the exact quotient lies past it. */
internal sealed record CorrectedQuotient(IntProvider Quotient, IntProvider Thousandths,
    ProviderPredicate IsNumeratorLarger);
