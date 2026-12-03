using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;

namespace KeigValCompiler.Generation.Lowered;

/* A KGVL function lowered into the intermediate form, from which the datapack's functions are written: its body,
 * over registers of its own, one for each of its parameters and locals of a type a score holds, int or bool, and
 * its temporaries, each of which holds what one statement works out on the way and is used again by later
 * statements. Only a call which can lead back into the function can change them. Its parameters' registers exist
 * from the start, so that a call can give them values while the function's body is still being lowered, as a
 * call to itself does; its body is filled in as it is lowered.
 *
 * Two more registers of its own carry what the datapack functions a body is written as tell each other, and are
 * read right after they are given a value, never across a call: the returned value, which a "return" inside a
 * branch's function or a loop's puts the value it returns into, and the outcome, which tells a loop's function
 * whether a branch's function which ended its round did so by returning from the KGVL function. */
internal sealed class LoweredFunction
{
    // Internal fields.
    internal PackFunction Function { get; private init; }
    internal IReadOnlyDictionary<FunctionParameter, Register> Parameters { get; private init; }
    internal IReadOnlyDictionary<LocalSymbol, Register> Locals { get; private init; }
    internal IReadOnlyList<Register> Temporaries { get; private init; }
    internal LoweredBlock Body { get; private init; }

    /* Whether the function gives its caller a value. */
    internal bool IsReturningValue { get; private init; }

    /* Whether the value the function gives is a bool, 1 or 0, so that it is true exactly when it is not 0. */
    internal bool IsReturningBool { get; private init; }

    /* Where a "return" which does not end the function's own datapack function puts its value. */
    internal Register ReturnedValue { get; private init; }

    /* Whether a loop's round ended by a branch's function returned from the function, 1, or not, 0. */
    internal Register Outcome { get; private init; }

    /* Every register of the function's own: its parameters' in their order, then its locals', then its
     * temporaries. */
    internal IEnumerable<Register> Registers => Parameters.Values.Concat(Locals.Values).Concat(Temporaries);


    // Constructors.
    internal LoweredFunction(PackFunction function,
        IReadOnlyDictionary<FunctionParameter, Register> parameters,
        IReadOnlyDictionary<LocalSymbol, Register> locals,
        IReadOnlyList<Register> temporaries,
        LoweredBlock body,
        bool isReturningValue,
        bool isReturningBool,
        Register returnedValue,
        Register outcome)
    {
        Function = function ?? throw new ArgumentNullException(nameof(function));
        Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        Locals = locals ?? throw new ArgumentNullException(nameof(locals));
        Temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));
        Body = body ?? throw new ArgumentNullException(nameof(body));
        IsReturningValue = isReturningValue;
        IsReturningBool = isReturningBool;
        ReturnedValue = returnedValue ?? throw new ArgumentNullException(nameof(returnedValue));
        Outcome = outcome ?? throw new ArgumentNullException(nameof(outcome));
    }
}
