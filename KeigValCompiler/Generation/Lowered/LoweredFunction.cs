using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;

namespace KeigValCompiler.Generation.Lowered;

/* A KGVL function lowered into the intermediate form, from which the datapack's functions are written: its body,
 * over registers of its own, one for each of its parameters and locals of a type a score holds, int or bool, and
 * its temporaries, each of which holds what one statement works out on the way and is used again by later
 * statements. Only a call which can lead back into the function can change them. */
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


    // Constructors.
    internal LoweredFunction(PackFunction function,
        IReadOnlyDictionary<FunctionParameter, Register> parameters,
        IReadOnlyDictionary<LocalSymbol, Register> locals,
        IReadOnlyList<Register> temporaries,
        LoweredBlock body,
        bool isReturningValue)
    {
        Function = function ?? throw new ArgumentNullException(nameof(function));
        Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        Locals = locals ?? throw new ArgumentNullException(nameof(locals));
        Temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));
        Body = body ?? throw new ArgumentNullException(nameof(body));
        IsReturningValue = isReturningValue;
    }
}
