using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "store result|success score <score>": puts the result of what follows, or whether it succeeded, into a
 * register's score. */
internal sealed class StoreScoreClause : ExecuteClause
{
    // Internal fields.
    internal StoreKind Kind { get; private init; }
    internal Register Target { get; private init; }
    internal override bool CanEndCommand => false;


    // Constructors.
    internal StoreScoreClause(StoreKind kind, Register target)
    {
        Kind = kind;
        Target = target ?? throw new ArgumentNullException(nameof(target));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.STORE, GetWord(Kind),
            CommandSyntax.SCORE, DatapackCommand.WriteScore(Target, names));
    }
}
