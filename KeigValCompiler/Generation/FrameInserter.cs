using System.Globalization;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* Keeps a function's registers across the calls which can lead back into it, on the main storage's stack, as
 * spec/control_flow.md describes, by putting frame statements into its body once it is lowered. Before such a
 * call, each register of the function's own which is live after it is saved in the current frame, but for the one
 * the call's value goes into, and after the call each is read back; a call with nothing live after it saves
 * nothing. The saves come before the call's arguments block, which gives the parameters of a function calling
 * itself their new values.
 *
 * Every block has frames of its own: the frame is pushed before the first call of the block's own statements which
 * saves something, and removed after the last one's registers are read back, so that a part of the function making
 * no such call, as a base case returning before its calls, pushes nothing. A frame pushed in a loop's body is
 * removed in the same round. A "return", "break" or "continue" between a block's push and its removal which leaves
 * the block removes the frame first: every "return", and every "break" and "continue" of a loop around the block,
 * however deep in the block's statements it is, so that each frame a path pushes is removed once on it.
 *
 * Each register saved keeps one key within the function, and registers which are never live at the same time may
 * share one. The keys are numbered, every function's first being the same, as two functions' frames never meet. A
 * register still holding the value kept under its key in the block's frame, as nothing has given it another since it
 * was saved or read back, is not saved again. */
internal sealed class FrameInserter
{
    // Static fields.
    private const string KEY_DEBUG_NAME_PREFIX = "frame key ";


    // Private fields.
    private readonly CallGraph _graph;

    /* The keys of frames, by their number. */
    private readonly List<StorageKey> _keys = new();


    // Constructors.
    internal FrameInserter(CallGraph graph)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    }


    // Internal methods.
    /* Puts the frame statements a function needs into its body. */
    internal void Insert(LoweredFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));

        /* The registers each call which can lead back saves, in the order of the function's registers. */
        Liveness Live = new(function);
        Dictionary<LoweredCall, List<Register>> Saves = new(ReferenceEqualityComparer.Instance);
        foreach (LoweredCall Call in CallGraph.GetCalls(function.Body).Where(
            call => _graph.CanLeadBack(function, call)))
        {
            IReadOnlySet<Register> LiveAfter = Live.GetLiveAfter(Call);
            List<Register> Saved = function.Registers.Where(register => LiveAfter.Contains(register)
                && !ReferenceEquals(register, Call.Result)).ToList();
            if (Saved.Count > 0)
            {
                Saves.Add(Call, Saved);
            }
        }
        if (Saves.Count > 0)
        {
            Dictionary<Register, StorageKey> Keys = AssignKeys(Saves.Values.SelectMany(saved => saved), Live);
            InsertFrames(function, function.Body, Saves, Keys);
        }
    }


    // Private static methods.
    /* Whether a statement leaves a block: a "return", or a "break" or a "continue" of a loop which is not among the
     * loops inside the block. */
    private static bool IsLeaving(LoweredStatement statement, IReadOnlySet<LoweredLoopLabel> innerLoops)
    {
        return statement switch
        {
            LoweredReturn => true,
            LoweredBreak Break => !innerLoops.Contains(Break.Loop),
            LoweredContinue Continue => !innerLoops.Contains(Continue.Loop),
            _ => false
        };
    }

    /* Puts a removal of the current frame before every statement in a statement's blocks which leaves the block the
     * statement is in, the loops the statement holds being inside that block. */
    private static void InsertRemovals(LoweredStatement statement, IReadOnlySet<LoweredLoopLabel> innerLoops)
    {
        if (statement is LoweredLoop Loop)
        {
            HashSet<LoweredLoopLabel> WithLoop = new(innerLoops, ReferenceEqualityComparer.Instance);
            WithLoop.Add(Loop.Label);
            innerLoops = WithLoop;
        }
        foreach (LoweredBlock Block in statement.Blocks)
        {
            for (int Index = Block.Statements.Count - 1; Index >= 0; Index--)
            {
                LoweredStatement Inner = Block.Statements[Index];
                if (IsLeaving(Inner, innerLoops))
                {
                    Block.Statements.Insert(Index, new LoweredPopFrame());
                }
                else
                {
                    InsertRemovals(Inner, innerLoops);
                }
            }
        }
    }

    /* Every register a statement gives a value, the statements of its blocks included. */
    private static IEnumerable<Register> GetAllWrites(LoweredStatement statement)
    {
        return statement.Writes.Concat(statement.Blocks.SelectMany(block => block.Statements)
            .SelectMany(GetAllWrites));
    }


    // Private methods.
    /* Puts the frame statements into a block and every block its statements hold. */
    private void InsertFrames(LoweredFunction function,
        LoweredBlock block,
        Dictionary<LoweredCall, List<Register>> saves,
        Dictionary<Register, StorageKey> keys)
    {
        foreach (LoweredBlock Inner in block.Statements.SelectMany(statement => statement.Blocks))
        {
            InsertFrames(function, Inner, saves, keys);
        }

        List<int> Saving = Enumerable.Range(0, block.Statements.Count).Where(index =>
            (block.Statements[index] is LoweredCall Call) && saves.ContainsKey(Call)).ToList();
        if (Saving.Count == 0)
        {
            return;
        }

        /* The block again, with the frame statements; the registers holding what is kept under their keys. */
        int First = Saving[0];
        int Last = Saving[^1];
        List<LoweredStatement> Statements = new();
        HashSet<Register> Kept = new(ReferenceEqualityComparer.Instance);
        HashSet<LoweredLoopLabel> NoLoops = new(ReferenceEqualityComparer.Instance);
        for (int Index = 0; Index < block.Statements.Count; Index++)
        {
            LoweredStatement Statement = block.Statements[Index];
            if ((Statement is not LoweredCall Call) || !saves.TryGetValue(Call, out List<Register>? Saved))
            {
                if ((Index > First) && (Index < Last))
                {
                    if (IsLeaving(Statement, NoLoops))
                    {
                        Statements.Add(new LoweredPopFrame());
                    }
                    InsertRemovals(Statement, NoLoops);
                }
                Statements.Add(Statement);
                Forget(Kept, function, Statement);
                continue;
            }

            if (Index == First)
            {
                Statements.Add(new LoweredPushFrame());
            }
            Statements.AddRange(Saved.Where(register => !Kept.Contains(register))
                .Select(register => new LoweredSave(register, keys[register])));
            Statements.Add(Call);
            Statements.AddRange(Saved.Select(register => new LoweredRestore(register, keys[register])));
            Kept.Clear();
            Kept.UnionWith(Saved);
            if (Index == Last)
            {
                Statements.Add(new LoweredPopFrame());
            }
        }
        block.Statements.Clear();
        block.Statements.AddRange(Statements);
    }

    /* Takes out of the registers holding what is kept under their keys those a statement can give another value:
     * those it or a statement of its blocks gives one, and every one when it holds a call which can lead back into
     * the function. */
    private void Forget(HashSet<Register> kept, LoweredFunction function, LoweredStatement statement)
    {
        kept.ExceptWith(GetAllWrites(statement));
        LoweredBlock Held = new();
        Held.Statements.Add(statement);
        if (CallGraph.GetCalls(Held).Any(call => _graph.CanLeadBack(function, call)))
        {
            kept.Clear();
        }
    }

    /* A key for each register saved, in the order they are first saved: the first one which no register live
     * at the same time as it has been given. */
    private Dictionary<Register, StorageKey> AssignKeys(IEnumerable<Register> saved, Liveness live)
    {
        Dictionary<Register, StorageKey> Keys = new(ReferenceEqualityComparer.Instance);
        List<(Register Register, int Number)> Given = new();
        foreach (Register Register in saved.Distinct<Register>(ReferenceEqualityComparer.Instance))
        {
            int Number = 0;
            while (Given.Any(other => (other.Number == Number) && live.IsLiveTogether(Register, other.Register)))
            {
                Number++;
            }
            Given.Add((Register, Number));
            Keys.Add(Register, GetKey(Number));
        }
        return Keys;
    }

    /* The key of a number, made when first asked for. */
    private StorageKey GetKey(int number)
    {
        while (_keys.Count <= number)
        {
            _keys.Add(StorageKey.CreateGenerated(KEY_DEBUG_NAME_PREFIX
                + _keys.Count.ToString(CultureInfo.InvariantCulture)));
        }
        return _keys[number];
    }
}
