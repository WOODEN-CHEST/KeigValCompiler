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
