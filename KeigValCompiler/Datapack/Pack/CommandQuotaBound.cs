using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Pack;

/* The most of the command quota a call of a function of a datapack's model can cost, as Java 26.3 counts it, which
 * agents/minecraft-quirks.md describes: the call itself, 1, then what each of the function's commands costs, every
 * test counted as passing, so that the bound is at least what any run of the function costs. A function which leads
 * back into itself by its calls, as a loop's rounds and recursion do, has no such bound, and neither has one holding
 * a command whose cost cannot be known when compiling, such as a macro line which can become any command, or
 * calling such a function. Each function's bound is worked out once. A bound above MAX_COUNTED, more than any game
 * rule holds, is counted as MAX_COUNTED, so that counting stays within a long however many calls the functions
 * make. */
internal sealed class CommandQuotaBound
{
    // Static fields.
    internal const long MAX_COUNTED = (long)int.MaxValue + 1;

    /* What a call of a function costs before the function runs anything. */
    private const long CALL_COST = 1;


    // Private fields.
    private readonly Dictionary<DatapackFunction, long?> _bounds = new(ReferenceEqualityComparer.Instance);

    /* The functions whose bound is being worked out, which a call reaching them again leads back into. */
    private readonly HashSet<DatapackFunction> _counting = new(ReferenceEqualityComparer.Instance);


    // Internal methods.
    /* The most a call of the function can cost, or null when it has no bound. */
    internal long? GetMostCost(DatapackFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));

        if (_bounds.TryGetValue(function, out long? Known))
        {
            return Known;
        }
        if (!_counting.Add(function))
        {
            return null;
        }
        long? Total = CALL_COST;
        foreach (DatapackCommand Command in function.Commands)
        {
            long? Cost = Command.GetMostCost(GetMostCost);
            Total = ((Total == null) || (Cost == null)) ? null : Math.Min(Total.Value + Cost.Value, MAX_COUNTED);
        }
        _counting.Remove(function);
        _bounds.Add(function, Total);
        return Total;
    }
}
