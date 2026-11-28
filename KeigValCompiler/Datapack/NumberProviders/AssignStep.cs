using System.Text;

namespace KeigValCompiler.Datapack.NumberProviders;

/* Sets a register to an int provider's value, which is one command in game:
 *     execute store result score <holder> <objective> run compute default integer <provider>
 * The value is worked out in full before the register is set, so it may read the register's old value. The
 * provider is the command's whole argument, which IntProvider.ToArgumentText writes so that the command does
 * not read it as a reference to a file. */
internal sealed class AssignStep : ProgramStep
{
    // Internal fields.
    internal Register Target { get; private init; }
    internal IntProvider Value { get; private init; }


    // Constructors.
    internal AssignStep(Register target, IntProvider value)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }


    // Internal methods.
    internal override void Run(EvaluationContext context)
    {
        context.CountCommand();
        context.Write(Target, Value.Evaluate(context));
    }

    internal override IEnumerable<string> ToCommands(IProviderNameResolver names)
    {
        return new string[] { ToCommand(names) };
    }

    internal string ToCommand(IProviderNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        StringBuilder Command = new();
        Command.Append(ProviderSyntax.ASSIGNMENT_COMMAND_START)
            .Append(ProviderSyntax.COMMAND_ARGUMENT_SEPARATOR).Append(names.GetScoreHolder(Target))
            .Append(ProviderSyntax.COMMAND_ARGUMENT_SEPARATOR).Append(names.GetObjective(Target))
            .Append(ProviderSyntax.COMMAND_ARGUMENT_SEPARATOR).Append(ProviderSyntax.ASSIGNMENT_COMMAND_RUN)
            .Append(ProviderSyntax.COMMAND_ARGUMENT_SEPARATOR)
            .Append(Value.ToArgumentText(names));
        return Command.ToString();
    }


    // Inherited methods.
    public override string ToString() => $"the assignment to \"{Target}\"";
}
