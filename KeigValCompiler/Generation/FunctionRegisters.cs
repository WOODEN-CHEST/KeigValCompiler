using System.Globalization;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Semantician.Binding;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Generation;

/* The registers of a function being lowered, each its own: one for each of its parameters and locals of a type a
 * score holds, its temporaries, and the two through which the datapack functions its body is written as tell each
 * other what happened, the returned value and the outcome. A local's is made when it is first asked for. A
 * temporary holds what a statement works out on the way, and once the statement is lowered, the temporaries are free
 * for the statements after it. Each register is named for messages after the function and what it holds, a
 * temporary by its number. */
internal sealed class FunctionRegisters
{
    // Static fields.
    private const char NAME_SEPARATOR = '.';
    private const string RETURNED_VALUE_NAME = "returned value";
    private const string OUTCOME_NAME = "outcome";


    // Internal fields.
    internal IReadOnlyDictionary<FunctionParameter, Register> Parameters => _parameters;
    internal IReadOnlyDictionary<LocalSymbol, Register> Locals => _locals;
    internal IReadOnlyList<Register> Temporaries => _temporaries;
    internal Register ReturnedValue { get; private init; }
    internal Register Outcome { get; private init; }


    // Private fields.
    private readonly string _functionName;
    private readonly Dictionary<FunctionParameter, Register> _parameters = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<LocalSymbol, Register> _locals = new(ReferenceEqualityComparer.Instance);
    private readonly List<Register> _temporaries = new();

    /* How many temporaries the statement being lowered has taken, the first ones of the list. */
    private int _takenTemporaryCount = 0;


    // Constructors.
    internal FunctionRegisters(string functionName)
    {
        _functionName = functionName ?? throw new ArgumentNullException(nameof(functionName));
        ReturnedValue = new(_functionName + NAME_SEPARATOR + RETURNED_VALUE_NAME);
        Outcome = new(_functionName + NAME_SEPARATOR + OUTCOME_NAME);
    }


    // Internal static methods.
    /* Whether a score holds values of a type: int, and bool as 1 for true and 0 for false. */
    internal static bool IsKeptInScore(SemanticType? type)
    {
        return (type != null) && (NumericTypes.IsLibraryType(type, LibraryTypes.Int32)
            || NumericTypes.IsLibraryType(type, LibraryTypes.Boolean));
    }


    // Internal methods.
    /* Gives a parameter a register, which only one of a type a score holds has. */
    internal void AddParameter(FunctionParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter, nameof(parameter));
        _parameters.Add(parameter, new(_functionName + NAME_SEPARATOR + parameter.SelfIdentifier.SourceCodeName));
    }

    /* The register of a local of a type a score holds, made when first asked for. */
    internal Register GetLocal(LocalSymbol local)
    {
        ArgumentNullException.ThrowIfNull(local, nameof(local));
        if (!_locals.TryGetValue(local, out Register? Found))
        {
            Found = new(_functionName + NAME_SEPARATOR + local.Name);
            _locals.Add(local, Found);
        }
        return Found;
    }

    /* The register of the variable a value names, a local or a parameter, or null when it names none which has
     * one: a local of a type a score holds has one once it is declared. */
    internal Register? FindVariable(BoundExpression value)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        return value switch
        {
            BoundLocal Local => _locals.GetValueOrDefault(Local.Local),
            BoundParameter Parameter => _parameters.GetValueOrDefault(Parameter.Parameter),
            _ => null
        };
    }

    /* A temporary no other value of the statement being lowered holds. */
    internal Register TakeTemporary()
    {
        if (_takenTemporaryCount == _temporaries.Count)
        {
            _temporaries.Add(new(_functionName + NAME_SEPARATOR
                + _temporaries.Count.ToString(CultureInfo.InvariantCulture)));
        }
        _takenTemporaryCount++;
        return _temporaries[_takenTemporaryCount - 1];
    }

    /* Frees every temporary, once a statement is lowered. */
    internal void FreeTemporaries()
    {
        _takenTemporaryCount = 0;
    }
}
