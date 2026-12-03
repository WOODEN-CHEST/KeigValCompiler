using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "if|unless score <left> <comparison> <right>": passes when one register's score compares with another's as
 * given, or, for "unless", when it does not. An "execute" may end with it. */
internal sealed class ScoreComparisonClause : ExecuteClause
{
    // Internal fields.
    internal ExecuteTest Test { get; private init; }
    internal Register Left { get; private init; }
    internal ScoreComparison Comparison { get; private init; }
    internal Register Right { get; private init; }
    internal override bool CanEndCommand => true;


    // Constructors.
    internal ScoreComparisonClause(ExecuteTest test, Register left, ScoreComparison comparison, Register right)
    {
        Test = test;
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Comparison = comparison;
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }


    // Private static methods.
    private static string GetSymbol(ScoreComparison comparison)
    {
        return comparison switch
        {
            ScoreComparison.Less => CommandSyntax.COMPARISON_LESS,
            ScoreComparison.LessOrEqual => CommandSyntax.COMPARISON_LESS_OR_EQUAL,
            ScoreComparison.Equal => CommandSyntax.COMPARISON_EQUAL,
            ScoreComparison.GreaterOrEqual => CommandSyntax.COMPARISON_GREATER_OR_EQUAL,
            ScoreComparison.Greater => CommandSyntax.COMPARISON_GREATER,
            _ => throw new InvalidOperationException($"{comparison} is not a comparison of scores.")
        };
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, GetWord(Test), CommandSyntax.SCORE,
            DatapackCommand.WriteScore(Left, names), GetSymbol(Comparison),
            DatapackCommand.WriteScore(Right, names));
    }
}
