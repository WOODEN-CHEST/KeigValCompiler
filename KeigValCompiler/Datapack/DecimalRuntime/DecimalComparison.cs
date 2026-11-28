using KeigValCompiler.Datapack.NumberProviders;
using static KeigValCompiler.Datapack.DecimalRuntime.DecimalBlocks;
using static KeigValCompiler.Datapack.NumberProviders.Providers;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* Comparisons of decimals. Each is a single expression: a command when its value is stored, or none at all when
 * a predicate is tested by "execute if". As TwoIntDecimal's operators do, every comparison with NaN is false,
 * and so NaN differs from everything, itself included. */
internal static class DecimalComparison
{
    // Internal static methods.
    /* -1, 0 or 1: by sign, then by exponent, then by mantissa. Two values of the same sign have mantissas whose
     * difference fits an int. It means nothing for NaN, but does not fail on it. */
    internal static IntProvider Compare(DecimalOperand left, DecimalOperand right)
    {
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));
        IntProvider LeftSign = Sign(left.Mantissa);
        IntProvider RightSign = Sign(right.Mantissa);
        IntProvider LeftExponent = ClampExponent(left.Exponent);
        IntProvider RightExponent = ClampExponent(right.Exponent);
        /* A larger exponent means a larger magnitude, so the smaller number when both are negative. */
        return If(Not(IsEqual(LeftSign, RightSign)), Sign(Sub(LeftSign, RightSign)),
            If(IsEqual(LeftSign, 0), 0,
                If(Not(IsEqual(LeftExponent, RightExponent)),
                    Mul(LeftSign, Sign(Sub(LeftExponent, RightExponent))),
                    Sign(Sub(left.Mantissa, right.Mantissa)))));
    }

    internal static ProviderPredicate AreEqual(DecimalOperand left, DecimalOperand right)
    {
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));
        return AllOf(Not(IsNaN(left)), Not(IsNaN(right)), IsEqual(left.Mantissa, right.Mantissa),
            IsEqual(left.Exponent, right.Exponent));
    }

    internal static ProviderPredicate IsLessThan(DecimalOperand left, DecimalOperand right) =>
        IsOrdered(left, right, IsAtMost(Compare(left, right), -1));

    internal static ProviderPredicate IsLessThanOrEqual(DecimalOperand left, DecimalOperand right) =>
        IsOrdered(left, right, IsAtMost(Compare(left, right), 0));

    internal static ProviderPredicate IsGreaterThan(DecimalOperand left, DecimalOperand right) =>
        IsOrdered(left, right, IsAtLeast(Compare(left, right), 1));

    internal static ProviderPredicate IsGreaterThanOrEqual(DecimalOperand left, DecimalOperand right) =>
        IsOrdered(left, right, IsAtLeast(Compare(left, right), 0));


    // Private static methods.
    private static ProviderPredicate IsOrdered(DecimalOperand left, DecimalOperand right,
        ProviderPredicate order) => AllOf(Not(IsNaN(left)), Not(IsNaN(right)), order);
}
