using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* "if|unless function <function>": runs a function of the datapack, and passes when it returns a value other
 * than 0, or, for "unless", when it does not, a function ending without a "return" counting as one which fails.
 * It gives the function no arguments, so a macro function is refused. An "execute" cannot end with it. */
internal sealed class FunctionConditionClause : ExecuteClause
{
    // Internal fields.
    internal ExecuteTest Test { get; private init; }
    internal DatapackFunction Function { get; private init; }
    internal override bool CanEndCommand => false;


    // Constructors.
    internal FunctionConditionClause(ExecuteTest test, DatapackFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        if (function.IsMacro)
        {
            throw new ArgumentException($"The function made from \"{function.Origin}\" is a macro function, to "
                + "which a test of a function gives no arguments.", nameof(function));
        }
        Test = test;
        Function = function;
    }


    // Inherited methods.
    /* The call alone: the test of what the function returns costs nothing of its own. */
    internal override long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        return callCost(Function);
    }

    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, GetWord(Test), CommandSyntax.FUNCTION,
            names.GetFunctionName(Function));
    }
}
