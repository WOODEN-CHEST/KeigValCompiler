namespace KeigValCompiler.Datapack.NumberProviders;

/* Runs its body for as long as its condition holds, testing it before every run. In game a loop becomes a
 * recursive function, which runs the body and calls itself again if the condition still holds, and which is
 * entered by testing the condition once, so each test is a command, and is counted as one. How such functions
 * are laid out and named is for the datapack backend to decide, and it does not exist yet, so a loop cannot be
 * written as commands yet. A loop which runs more than MAX_ITERATION_COUNT times means a broken program: the
 * game's limit on commands, 65,536 for one function call unless a gamerule raises it, would cut it off. */
internal sealed class LoopStep : ProgramStep
{
    // Static fields.
    internal const int MAX_ITERATION_COUNT = 65_536;


    // Internal fields.
    internal ProviderPredicate Condition { get; private init; }
    internal ProviderProgram Body { get; private init; }


    // Constructors.
    internal LoopStep(ProviderPredicate condition, ProviderProgram body)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        Body = body ?? throw new ArgumentNullException(nameof(body));
    }


    // Internal methods.
    internal override void Run(EvaluationContext context)
    {
        for (int IterationCount = 0; ; IterationCount++)
        {
            int SwallowedBefore = context.SwallowedErrorCount;
            context.CountCommand();
            bool IsConditionMet = Condition.Test(context);
            if (context.SwallowedErrorCount != SwallowedBefore)
            {
                throw new InvalidOperationException($"The condition of {this} swallowed an error, which in "
                    + $"game is silently read as 0: {context.FirstSwallowedError}");
            }
            if (!IsConditionMet)
            {
                return;
            }
            if (IterationCount == MAX_ITERATION_COUNT)
            {
                throw new InvalidOperationException($"{this} ran {MAX_ITERATION_COUNT} times, more than the "
                    + "game runs by default.");
            }
            Body.Run(context);
        }
    }

    internal override IEnumerable<string> ToCommands(IProviderNameResolver names)
    {
        throw new NotImplementedException("A loop becomes a recursive function, and laying functions out is "
            + "the datapack backend's, which does not exist yet.");
    }


    // Inherited methods.
    public override string ToString() => $"the loop over \"{Body.Name}\"";
}
