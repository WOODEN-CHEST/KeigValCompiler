using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* "function <function>": runs a function of the datapack. A macro function is given the compound its macro lines
 * read their arguments from, "function <function> with storage <the main storage> [<path>]": the compound at a
 * place of the main storage, or the main storage itself. A function is given arguments exactly when it is a macro
 * function, as the game refuses to run one without them, and a plain one reads none. */
internal sealed class FunctionCommand : DatapackCommand
{
    // Internal fields.
    internal DatapackFunction Function { get; private init; }

    /* Where a macro function's arguments are read from: a place of the main storage, or null for the main storage
     * itself. Null for a plain function, which is given none. */
    internal StoragePlace? Arguments { get; private init; }


    // Constructors.
    /* A call of a plain function. */
    internal FunctionCommand(DatapackFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        if (function.IsMacro)
        {
            throw new ArgumentException($"The function made from \"{function.Origin}\" is a macro function, which "
                + "is run only with its arguments.", nameof(function));
        }
        Function = function;
    }

    /* A call of a macro function, its arguments read from a place of the main storage, or from the main storage
     * itself when the place is null. */
    internal FunctionCommand(DatapackFunction function, StoragePlace? arguments)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        if (!function.IsMacro)
        {
            throw new ArgumentException($"The function made from \"{function.Origin}\" is not a macro function, so "
                + "it reads no arguments.", nameof(function));
        }
        Function = function;
        Arguments = arguments;
    }


    // Inherited methods.
    /* The call alone: the word "function" costs nothing of its own. */
    internal override long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        return callCost(Function);
    }

    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        string Call = string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.FUNCTION,
            names.GetFunctionName(Function));
        if (!Function.IsMacro)
        {
            return Call;
        }
        string Source = (Arguments != null) ? Arguments.Write(names)
            : string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.STORAGE, names.GetMainStorage());
        return string.Join(CommandSyntax.ARGUMENT_SEPARATOR, Call, CommandSyntax.WITH, Source);
    }
}
