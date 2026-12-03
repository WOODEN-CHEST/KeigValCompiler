using System.Globalization;
using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* "schedule function <function> <ticks>t append": runs a function of the datapack a number of ticks later, from 1
 * up, as a top-level execution of its own, keeping what is already scheduled for it. The game cannot schedule a
 * function for the tick it is in, nor a macro function, which it would have to give arguments, so both are
 * refused. */
internal sealed class ScheduleFunctionCommand : DatapackCommand
{
    // Internal fields.
    internal DatapackFunction Function { get; private init; }
    internal int Ticks { get; private init; }


    // Constructors.
    internal ScheduleFunctionCommand(DatapackFunction function, int ticks)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        ArgumentOutOfRangeException.ThrowIfLessThan(ticks, 1, nameof(ticks));
        if (function.IsMacro)
        {
            throw new ArgumentException($"The function made from \"{function.Origin}\" is a macro function, which "
                + "the game does not schedule.", nameof(function));
        }
        Function = function;
        Ticks = ticks;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        string Time = Ticks.ToString(CultureInfo.InvariantCulture) + CommandSyntax.TICKS_UNIT;
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.SCHEDULE, CommandSyntax.FUNCTION,
            names.GetFunctionName(Function), Time, CommandSyntax.APPEND);
    }
}
