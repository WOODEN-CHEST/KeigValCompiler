using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* "return fail": ends the function, which fails: a store of its result or of its success puts 0, and a test of
 * it does not pass. */
internal sealed class ReturnFailCommand : DatapackCommand
{
    // Inherited methods.
    /* Nothing, as a return of a value. */
    internal override long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        return 0;
    }

    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.RETURN, CommandSyntax.FAIL);
    }
}
