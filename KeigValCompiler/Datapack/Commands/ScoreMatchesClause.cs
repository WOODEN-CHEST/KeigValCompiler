using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "if|unless score <score> matches <range>": passes when a register's score lies in a range, or, for "unless",
 * when it does not. An "execute" may end with it. */
internal sealed class ScoreMatchesClause : ExecuteClause
{
    // Internal fields.
    internal ExecuteTest Test { get; private init; }
    internal Register Register { get; private init; }
    internal ScoreRange Range { get; private init; }
    internal override bool CanEndCommand => true;


    // Constructors.
    internal ScoreMatchesClause(ExecuteTest test, Register register, ScoreRange range)
    {
        if ((range.Min == null) && (range.Max == null))
        {
            throw new ArgumentException("A range with no bound has no form the game reads.", nameof(range));
        }
        Test = test;
        Register = register ?? throw new ArgumentNullException(nameof(register));
        Range = range;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, GetWord(Test), CommandSyntax.SCORE,
            DatapackCommand.WriteScore(Register, names), CommandSyntax.MATCHES, Range.Write());
    }
}
