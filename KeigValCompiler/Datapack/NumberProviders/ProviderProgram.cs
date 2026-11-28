namespace KeigValCompiler.Datapack.NumberProviders;

/* Steps run in order: assignments, each one command in game, and loops. It is the shape a decimal operation
 * takes, which the compiler runs to work out a constant and the backend will write out as commands. Run takes a
 * command which fails, and an error which a predicate swallows, as a broken program, since in game either gives
 * a wrong answer silently: a failing "execute store" stores 0, and a predicate reads a failing provider as
 * 0. */
internal sealed class ProviderProgram
{
    // Internal fields.
    internal string Name { get; private init; }
    internal IReadOnlyList<ProgramStep> Steps => _steps;


    // Private fields.
    private readonly ProgramStep[] _steps;


    // Constructors.
    internal ProviderProgram(string name, IEnumerable<ProgramStep> steps)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        ArgumentNullException.ThrowIfNull(steps, nameof(steps));
        _steps = steps.ToArray();
        if (_steps.Contains(null))
        {
            throw new ArgumentNullException(nameof(steps));
        }
    }


    // Internal methods.
    internal void Run(EvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context, nameof(context));
        foreach (ProgramStep Step in _steps)
        {
            int SwallowedBefore = context.SwallowedErrorCount;
            try
            {
                Step.Run(context);
            }
            catch (ProviderFailureException Failure)
            {
                throw new InvalidOperationException($"In \"{Name}\", {Step} failed, which in game would "
                    + $"store 0: {Failure.Message}", Failure);
            }
            if (context.SwallowedErrorCount != SwallowedBefore)
            {
                throw new InvalidOperationException($"In \"{Name}\", {Step} swallowed an error, which in game "
                    + $"is silently read as 0: {context.FirstSwallowedError}");
            }
        }
    }

    /* The commands of a program without loops, one for each assignment. */
    internal IEnumerable<string> ToCommands(IProviderNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return _steps.SelectMany(Step => Step.ToCommands(names));
    }


    // Inherited methods.
    public override string ToString() => Name;
}
