using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* Which registers are live at each point of a function lowered into the intermediate form: those whose value is
 * read later, before anything gives them another. It is a backward analysis over the function's blocks: going back
 * from a block's end, a register is live before a statement when the statement reads it, or when it is live after
 * the statement and the statement does not give it a value. A statement holding a block of its own passes what is
 * live before it on to the start of its block, as a call does with its arguments block, which runs before it.
 * Nothing is live at the end of the function's body, nor after a return, which leaves the function, so that a
 * return is live only with what it reads. */
internal sealed class Liveness
{
    // Private fields.
    /* The registers live right after each statement, by the statement. */
    private readonly Dictionary<LoweredStatement, HashSet<Register>> _liveAfter =
        new(ReferenceEqualityComparer.Instance);

    /* The registers live at each point of the function, before and after each of its statements. */
    private readonly List<HashSet<Register>> _points = new();


    // Constructors.
    internal Liveness(LoweredFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        Analyze(function.Body, new(ReferenceEqualityComparer.Instance));
    }


    // Internal methods.
    /* The registers live right after a statement of the function. */
    internal IReadOnlySet<Register> GetLiveAfter(LoweredStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement, nameof(statement));
        if (!_liveAfter.TryGetValue(statement, out HashSet<Register>? Live))
        {
            throw new ArgumentException("The statement is not one of the function's.", nameof(statement));
        }
        return Live;
    }

    /* Whether two registers are ever live at the same point of the function. */
    internal bool IsLiveTogether(Register first, Register second)
    {
        ArgumentNullException.ThrowIfNull(first, nameof(first));
        ArgumentNullException.ThrowIfNull(second, nameof(second));
        return _points.Any(point => point.Contains(first) && point.Contains(second));
    }


    // Private methods.
    /* The registers live at the start of a block, from those live at its end, recording what is live after each
     * of its statements. */
    private HashSet<Register> Analyze(LoweredBlock block, HashSet<Register> liveAtEnd)
    {
        HashSet<Register> Live = liveAtEnd;
        _points.Add(Live);
        for (int Index = block.Statements.Count - 1; Index >= 0; Index--)
        {
            LoweredStatement Statement = block.Statements[Index];
            _liveAfter.Add(Statement, Live);
            Live = GetLiveBefore(Statement, Live);
            _points.Add(Live);
        }
        return Live;
    }

    /* The registers live right before a statement, from those live right after it. */
    private HashSet<Register> GetLiveBefore(LoweredStatement statement, HashSet<Register> liveAfter)
    {
        HashSet<Register> Live = new((statement is LoweredReturn) ? Enumerable.Empty<Register>() : liveAfter,
            ReferenceEqualityComparer.Instance);
        Live.ExceptWith(statement.Writes);
        Live.UnionWith(statement.Reads);
        return (statement is LoweredCall Call) ? Analyze(Call.Arguments, Live) : Live;
    }
}
