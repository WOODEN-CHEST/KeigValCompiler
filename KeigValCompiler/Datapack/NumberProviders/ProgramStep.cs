namespace KeigValCompiler.Datapack.NumberProviders;

/* One step of a ProviderProgram. */
internal abstract class ProgramStep
{
    // Internal methods.
    /* Runs the step. An assignment lets a ProviderFailureException through where its command would fail in
     * game, for the program holding it to report; a loop runs its body as a program, which reports that
     * itself, by throwing an InvalidOperationException. */
    internal abstract void Run(EvaluationContext context);

    internal abstract IEnumerable<string> ToCommands(IProviderNameResolver names);
}
