using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Two magnitudes of nine digits divided by two chunks of long division, as DecimalBlocks.DivideNineDigits builds
 * them: the four steps which work the quotient out; its first five or six digits, First, and its last three,
 * Second, which with one more where IsRemainderOver holds make floor(numerator * 10^p / divisor), of nine digits,
 * p being 8 where IsNumeratorLarger holds and 9 where it does not; and Remainder, what is left, from 0 up to the
 * divisor. */
internal sealed record LongDivision(IReadOnlyList<ProgramStep> Steps, IntProvider First, IntProvider Second,
    ProviderPredicate IsRemainderOver, IntProvider Remainder, ProviderPredicate IsNumeratorLarger)
{
    // Internal fields.
    /* floor(numerator * 10^p / divisor). */
    internal IntProvider Quotient => Add(Mul(First, DecimalBlocks.LIMB), Second, OneIf(IsRemainderOver));
}
