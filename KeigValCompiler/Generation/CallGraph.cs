using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* The calls the functions of a program lowered into the intermediate form make to each other, and the cycles among
 * them: the sets of functions each of which can lead by calls to every other, the strongly connected components of
 * the graph of calls, which Tarjan's algorithm finds. A call can lead back into the function making it exactly when
 * the function it calls is in the caller's set, as a call of a function to itself is. Since every function has
 * registers of its own, only such a call can change the caller's registers. */
internal sealed class CallGraph
{
    // Private fields.
    /* The number of the set each function is in. */
    private readonly Dictionary<LoweredFunction, int> _components = new(ReferenceEqualityComparer.Instance);

    /* What Tarjan's algorithm keeps while the graph is built: the order functions are first reached in, the
     * earliest each can reach among those whose set is not complete, and those functions, in the order reached. */
    private readonly Dictionary<LoweredFunction, int> _reachOrder = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<LoweredFunction, int> _earliestReached = new(ReferenceEqualityComparer.Instance);
    private readonly Stack<LoweredFunction> _open = new();
    private readonly HashSet<LoweredFunction> _isOpen = new(ReferenceEqualityComparer.Instance);


    // Constructors.
    /* The graph of the calls the functions make, each of which calls only functions among them. */
    internal CallGraph(IEnumerable<LoweredFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions, nameof(functions));
        foreach (LoweredFunction Function in functions)
        {
            if (!_reachOrder.ContainsKey(Function))
            {
                Connect(Function);
            }
        }
    }


    // Internal static methods.
    /* The calls a block makes, those of the blocks its statements hold included, in the order they are written.
     * A call's arguments block makes none. */
    internal static IEnumerable<LoweredCall> GetCalls(LoweredBlock block)
    {
        ArgumentNullException.ThrowIfNull(block, nameof(block));
        foreach (LoweredStatement Statement in block.Statements)
        {
            if (Statement is LoweredCall Call)
            {
                yield return Call;
                continue;
            }
            foreach (LoweredCall Inner in Statement.Blocks.SelectMany(GetCalls))
            {
                yield return Inner;
            }
        }
    }

    /* The functions a function calls, each once, in the order first called. */
    internal static IEnumerable<LoweredFunction> GetCallees(LoweredFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        return GetCalls(function.Body).Select(call => call.Callee)
            .Distinct<LoweredFunction>(ReferenceEqualityComparer.Instance);
    }


    // Internal methods.
    /* Whether a call a function makes can lead back into the function, which can then change its registers. */
    internal bool CanLeadBack(LoweredFunction caller, LoweredCall call)
    {
        ArgumentNullException.ThrowIfNull(caller, nameof(caller));
        ArgumentNullException.ThrowIfNull(call, nameof(call));
        return GetComponent(caller) == GetComponent(call.Callee);
    }


    // Private methods.
    private int GetComponent(LoweredFunction function)
    {
        if (!_components.TryGetValue(function, out int Component))
        {
            throw new ArgumentException($"\"{function.Function}\" is not among the graph's functions.",
                nameof(function));
        }
        return Component;
    }

    /* Tarjan's step: reaches a function, then each function it calls which has not been reached, and completes the
     * set of the functions reached from it which can reach it back, when no function reached earlier can be reached
     * from them. */
    private void Connect(LoweredFunction function)
    {
        int Order = _reachOrder.Count;
        _reachOrder.Add(function, Order);
        _earliestReached.Add(function, Order);
        _open.Push(function);
        _isOpen.Add(function);

        foreach (LoweredFunction Callee in GetCallees(function))
        {
            if (!_reachOrder.ContainsKey(Callee))
            {
                Connect(Callee);
                _earliestReached[function] = Math.Min(_earliestReached[function], _earliestReached[Callee]);
            }
            else if (_isOpen.Contains(Callee))
            {
                _earliestReached[function] = Math.Min(_earliestReached[function], _reachOrder[Callee]);
            }
        }

        if (_earliestReached[function] != Order)
        {
            return;
        }
        int Component = _components.Count;
        LoweredFunction Member;
        do
        {
            Member = _open.Pop();
            _isOpen.Remove(Member);
            _components.Add(Member, Component);
        } while (!ReferenceEquals(Member, function));
    }
}
