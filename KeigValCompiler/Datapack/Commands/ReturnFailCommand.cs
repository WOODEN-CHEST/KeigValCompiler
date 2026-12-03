namespace KeigValCompiler.Datapack.Commands;

/* "return fail": ends the function, which fails: a store of its result or of its success puts 0, and a test of
 * it does not pass. */
internal sealed class ReturnFailCommand : DatapackCommand
{
    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.RETURN, CommandSyntax.FAIL);
    }
}
