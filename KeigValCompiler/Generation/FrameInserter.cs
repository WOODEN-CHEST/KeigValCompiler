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
 * itself their new values. The frame is pushed before the first call which saves something and removed after the
 * last one's registers are read back, so that a part of the function making no such call pushes nothing.
 *
 * Each register saved keeps one key within the function, and registers which are never live at the same time may
 * share one. The keys are numbered, every function's first being the same, as two functions' frames never meet. A
 * register still holding the value kept under its key, as nothing has given it another since it was saved or read
 * back, is not saved again. */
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
        if (Saves.Count == 0)
        {
            return;
        }

        /* The body again, with the frame statements; the registers holding what is kept under their keys. */
        Dictionary<Register, StorageKey> Keys = AssignKeys(Saves.Values.SelectMany(saved => saved), Live);
        List<LoweredStatement> Statements = new();
        HashSet<Register> Kept = new(ReferenceEqualityComparer.Instance);
        int RemainingCount = Saves.Count;
        foreach (LoweredStatement Statement in function.Body.Statements)
        {
            if ((Statement is not LoweredCall Call) || !Saves.TryGetValue(Call, out List<Register>? Saved))
            {
                Statements.Add(Statement);
                Forget(Kept, function, Statement);
                continue;
            }

            if (RemainingCount == Saves.Count)
            {
                Statements.Add(new LoweredPushFrame());
            }
            Statements.AddRange(Saved.Where(register => !Kept.Contains(register))
                .Select(register => new LoweredSave(register, Keys[register])));
            Statements.Add(Call);
            Statements.AddRange(Saved.Select(register => new LoweredRestore(register, Keys[register])));
            Kept.Clear();
            Kept.UnionWith(Saved);
            RemainingCount--;
            if (RemainingCount == 0)
            {
                Statements.Add(new LoweredPopFrame());
            }
        }
        function.Body.Statements.Clear();
        function.Body.Statements.AddRange(Statements);
    }


    // Private methods.
    /* Takes out of the registers holding what is kept under their keys those a statement can give another value:
     * those it gives one, those its arguments block gives one when it is a call, and every one when it is a call
     * which can lead back into the function. */
    private void Forget(HashSet<Register> kept, LoweredFunction function, LoweredStatement statement)
    {
        kept.ExceptWith(statement.Writes);
        if (statement is LoweredCall Call)
        {
            kept.ExceptWith(Call.Arguments.Statements.SelectMany(argument => argument.Writes));
            if (_graph.CanLeadBack(function, Call))
            {
                kept.Clear();
            }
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
