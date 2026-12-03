using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "scoreboard objectives add <objective> dummy": makes the objective of a register, whose score only commands
 * change. It fails when the objective exists already. */
internal sealed class ObjectiveAddCommand : DatapackCommand
{
    // Internal fields.
    internal Register Register { get; private init; }


    // Constructors.
    internal ObjectiveAddCommand(Register register)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCOREBOARD, CommandSyntax.OBJECTIVES,
            CommandSyntax.ADD, names.GetObjective(Register), CommandSyntax.CRITERION_DUMMY);
    }
}
