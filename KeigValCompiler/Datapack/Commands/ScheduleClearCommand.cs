using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* "schedule clear <function>": removes every run of a function of the datapack which is scheduled. */
internal sealed class ScheduleClearCommand : DatapackCommand
{
    // Internal fields.
    internal DatapackFunction Function { get; private init; }


    // Constructors.
    internal ScheduleClearCommand(DatapackFunction function)
    {
        Function = function ?? throw new ArgumentNullException(nameof(function));
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCHEDULE, CommandSyntax.CLEAR,
            names.GetFunctionName(Function));
    }
}
