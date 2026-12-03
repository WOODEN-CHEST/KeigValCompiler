using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "scoreboard players operation <target> <operator> <source>": works out a register's score from its own and
 * another register's, as the operator says. Its result is the target's new score. */
internal sealed class ScoreOperationCommand : DatapackCommand
{
    // Internal fields.
    internal Register Target { get; private init; }
    internal ScoreOperator Operator { get; private init; }
    internal Register Source { get; private init; }


    // Constructors.
    internal ScoreOperationCommand(Register target, ScoreOperator scoreOperator, Register source)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Operator = scoreOperator;
        Source = source ?? throw new ArgumentNullException(nameof(source));
    }


    // Private static methods.
    private static string GetSymbol(ScoreOperator scoreOperator)
    {
        return scoreOperator switch
        {
            ScoreOperator.Assign => CommandSyntax.OPERATOR_ASSIGN,
            ScoreOperator.Add => CommandSyntax.OPERATOR_ADD,
            ScoreOperator.Subtract => CommandSyntax.OPERATOR_SUBTRACT,
            ScoreOperator.Multiply => CommandSyntax.OPERATOR_MULTIPLY,
            ScoreOperator.FloorDivide => CommandSyntax.OPERATOR_FLOOR_DIVIDE,
            ScoreOperator.FloorModulo => CommandSyntax.OPERATOR_FLOOR_MODULO,
            ScoreOperator.Min => CommandSyntax.OPERATOR_MIN,
            ScoreOperator.Max => CommandSyntax.OPERATOR_MAX,
            ScoreOperator.Swap => CommandSyntax.OPERATOR_SWAP,
            _ => throw new InvalidOperationException($"{scoreOperator} is not an operator of scores.")
        };
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCOREBOARD, CommandSyntax.PLAYERS,
            CommandSyntax.OPERATION, WriteScore(Target, names), GetSymbol(Operator), WriteScore(Source, names));
    }
}
