using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.Commands;

/* "scoreboard objectives remove <objective>": removes the objective of a register, with every score in it. */
internal sealed class ObjectiveRemoveCommand : DatapackCommand
{
    // Internal fields.
    internal Register Register { get; private init; }


    // Constructors.
    internal ObjectiveRemoveCommand(Register register)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCOREBOARD, CommandSyntax.OBJECTIVES,
            CommandSyntax.REMOVE, names.GetObjective(Register));
    }
}
