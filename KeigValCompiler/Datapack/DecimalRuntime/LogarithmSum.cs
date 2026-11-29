using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* A logarithm's magnitude as DecimalLogarithm sums it: High, Middle and Low, in units of 10^k, 10^(k - 9) and
 * 10^(k - 18), k being the base's unit offset, the two lower ones each below 10^9; and Difference, the D of the
 * reduction, u = D / 10^10, from which a magnitude too small for Low to hold twelve digits of is worked out
 * again. */
internal sealed record LogarithmSum(IntProvider High, IntProvider Middle, IntProvider Low, IntProvider Difference);
