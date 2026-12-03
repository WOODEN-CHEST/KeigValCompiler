using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* A clause of an "execute" command, before what it runs: a condition, which stops the command when its test
 * fails, or a store, which puts the result of what follows into a score or into the main storage. */
internal abstract class ExecuteClause
{
    // Internal fields.
    /* Whether an "execute" may end with this clause, with no command to run, its result then the clause's
     * test. */
    internal abstract bool CanEndCommand { get; }


    // Internal methods.
    internal abstract string Write(IDatapackNameResolver names);

    /* What the clause costs of the command quota when it is reached, as Java 26.3 counts it: 1, even when its test
     * fails, unless a kind of clause says otherwise. A call costs what callCost gives for the function it calls.
     * Null when what it costs cannot be known when compiling. */
    internal virtual long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        return 1;
    }


    // Protected static methods.
    protected static string GetWord(ExecuteTest test)
    {
        return test switch
        {
            ExecuteTest.If => CommandSyntax.IF,
            ExecuteTest.Unless => CommandSyntax.UNLESS,
            _ => throw new InvalidOperationException($"{test} is not a test of a condition.")
        };
    }

    protected static string GetWord(StoreKind kind)
    {
        return kind switch
        {
            StoreKind.Result => CommandSyntax.RESULT,
            StoreKind.Success => CommandSyntax.SUCCESS,
            _ => throw new InvalidOperationException($"{kind} is not what a store puts.")
        };
    }
}
