using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Holds when one register's value compares with another's as the operator says. */
internal sealed class LoweredComparison : LoweredCondition
{
    // Internal fields.
    internal Register Left { get; private init; }
    internal LoweredComparisonOperator Operator { get; private init; }
    internal Register Right { get; private init; }
    internal override IEnumerable<Register> Reads => new[] { Left, Right };
    internal override bool IsSingleTest => true;


    // Constructors.
    internal LoweredComparison(Register left, LoweredComparisonOperator comparisonOperator, Register right)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Operator = comparisonOperator;
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }
}
