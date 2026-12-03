using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* Which registers are live at each point of a function lowered into the intermediate form: those whose value is
 * read later, before anything gives them another. It is a backward analysis over the function's blocks: going back
 * from a block's end, a register is live before a statement when the statement reads it, or when it is live after
 * the statement and the statement does not give it a value. A call's arguments block runs before the call, so what
 * is live before the call is live at the block's end. An "if" tests its condition, then runs one of its blocks,
 * each ending where the "if" does. A loop's condition holding starts the body, and failing goes on after the loop,
 * and a round ends where the next one starts, so that what is live at the end of a round depends on what is live at
 * the start of the next: each pass over the function reads, at the end of each loop's rounds, what the pass before
 * found live at their start, starting from nothing, and passes are made until no pass finds more, which happens as
 * a pass can only add to what the one before found. What the last pass found is kept, a loop nested in others
 * costing one pass more rather than passes of its own for each pass of theirs. Nothing is live at the end of the
 * function's body, nor after a return, which leaves the function, so that a return is live only with what it reads;
 * after a "break", what is live after its loop is, and after a "continue", what is live where its loop's round goes
 * on: at its iterators, or at a "do"'s condition. */
internal sealed class Liveness
{
    // Private fields.
    /* The registers live right after each statement, by the statement. */
    private readonly Dictionary<LoweredStatement, HashSet<Register>> _liveAfter =
        new(ReferenceEqualityComparer.Instance);

    /* The registers live right after the condition of each "if" and loop is tested, by the statement. */
    private readonly Dictionary<LoweredStatement, HashSet<Register>> _liveAfterTest =
        new(ReferenceEqualityComparer.Instance);

    /* For each loop, the registers live after it, and those live where a "continue" goes on. */
    private readonly Dictionary<LoweredLoopLabel, HashSet<Register>> _liveAfterLoop =
        new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<LoweredLoopLabel, HashSet<Register>> _liveAtContinue =
        new(ReferenceEqualityComparer.Instance);

    /* For each loop, the registers live at the start of its rounds, as the passes so far found them. */
    private readonly Dictionary<LoweredLoopLabel, HashSet<Register>> _liveAtRoundStart =
        new(ReferenceEqualityComparer.Instance);

    /* The registers live at each point of the function, before and after each of its statements, in the last
     * pass. */
    private readonly List<HashSet<Register>> _points = new();

    /* Whether the pass being made found more registers live at the start of a loop's rounds than the one before. */
    private bool _isChanged = false;


    // Constructors.
    internal Liveness(LoweredFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        do
        {
            _isChanged = false;
            _points.Clear();
            Analyze(function.Body, new(ReferenceEqualityComparer.Instance));
        } while (_isChanged);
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

    /* The registers live right after the condition of an "if" or a loop of the function is tested. */
    internal IReadOnlySet<Register> GetLiveAfterTest(LoweredStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement, nameof(statement));
        if (!_liveAfterTest.TryGetValue(statement, out HashSet<Register>? Live))
        {
            throw new ArgumentException("The statement is no \"if\" or loop of the function's.", nameof(statement));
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


    // Private static methods.
    private static HashSet<Register> Union(IEnumerable<Register> first, IEnumerable<Register> second)
    {
        HashSet<Register> Live = new(first, ReferenceEqualityComparer.Instance);
        Live.UnionWith(second);
        return Live;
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
            _liveAfter[Statement] = Live;
            Live = GetLiveBefore(Statement, Live);
            _points.Add(Live);
        }
        return Live;
    }

    /* The registers live right before a statement, from those live right after it. */
    private HashSet<Register> GetLiveBefore(LoweredStatement statement, HashSet<Register> liveAfter)
    {
        switch (statement)
        {
            case LoweredReturn:
                return new(statement.Reads, ReferenceEqualityComparer.Instance);

            case LoweredBreak Break:
                return new(_liveAfterLoop[Break.Loop], ReferenceEqualityComparer.Instance);

            case LoweredContinue Continue:
                return new(_liveAtContinue[Continue.Loop], ReferenceEqualityComparer.Instance);

            case LoweredIf If:
                HashSet<Register> AfterTest = Union(Analyze(If.Then, liveAfter), Analyze(If.Else, liveAfter));
                _liveAfterTest[If] = AfterTest;
                return Union(AfterTest, If.Reads);

            case LoweredLoop Loop:
                return AnalyzeLoop(Loop, liveAfter);

            default:
                HashSet<Register> Live = new(liveAfter, ReferenceEqualityComparer.Instance);
                Live.ExceptWith(statement.Writes);
                Live.UnionWith(statement.Reads);
                return (statement is LoweredCall Call) ? Analyze(Call.Arguments, Live) : Live;
        }
    }

    /* The registers live at the start of a loop, the end of its rounds reading what the pass before found live at
     * their start, and what this pass finds kept for the next. */
    private HashSet<Register> AnalyzeLoop(LoweredLoop loop, HashSet<Register> liveAfter)
    {
        _liveAfterLoop[loop.Label] = liveAfter;
        bool CanStop = (loop.Condition != null) || !loop.IsEndless;
        bool CanRepeat = (loop.Condition != null) || loop.IsEndless;
        if (!_liveAtRoundStart.TryGetValue(loop.Label, out HashSet<Register>? Start))
        {
            Start = new(ReferenceEqualityComparer.Instance);
            _liveAtRoundStart.Add(loop.Label, Start);
        }

        HashSet<Register> NextStart;
        if (loop.IsTestedFirst)
        {
            HashSet<Register> AtIterators = Analyze(loop.Iterators, Union(Start, Array.Empty<Register>()));
            _liveAtContinue[loop.Label] = AtIterators;
            HashSet<Register> AfterTest = Union(Analyze(loop.Body, AtIterators), Array.Empty<Register>());
            if (CanStop)
            {
                AfterTest.UnionWith(liveAfter);
            }
            _liveAfterTest[loop] = AfterTest;
            NextStart = Analyze(loop.ConditionBlock, Union(AfterTest, loop.Reads));
        }
        else
        {
            HashSet<Register> AfterTest = new(CanRepeat ? Start : Enumerable.Empty<Register>(),
                ReferenceEqualityComparer.Instance);
            if (CanStop)
            {
                AfterTest.UnionWith(liveAfter);
            }
            _liveAfterTest[loop] = AfterTest;
            HashSet<Register> AtCondition = Analyze(loop.Iterators,
                Analyze(loop.ConditionBlock, Union(AfterTest, loop.Reads)));
            _liveAtContinue[loop.Label] = AtCondition;
            NextStart = Analyze(loop.Body, AtCondition);
        }

        if (!NextStart.IsSubsetOf(Start))
        {
            Start.UnionWith(NextStart);
            _isChanged = true;
        }
        return Union(Start, Array.Empty<Register>());
    }
}
