using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Calls a function of the program, lowered into the intermediate form: first its arguments, a block giving the
 * called function's parameters their values, then the function, whose value goes into the result register when it
 * returns one which is used. The block holds no call, so that nothing runs between the parameters being given
 * their values and the call; an argument which calls a function is worked out before the call statement, into its
 * parameter or into a temporary which the block copies. The call reads the called function's parameters and gives
 * the result register a value; what the function runs may change the registers of every function it can lead to,
 * the caller's own when it can lead back into the caller. */
internal sealed class LoweredCall : LoweredStatement
{
    // Internal fields.
    internal LoweredFunction Callee { get; private init; }

    /* The statements giving the called function's parameters their values, which run before it. */
    internal LoweredBlock Arguments { get; private init; }

    /* The register the function's value goes into, or null for a function returning nothing, or a value nobody
     * uses. */
    internal Register? Result { get; private init; }

    internal override IEnumerable<Register> Reads => Callee.Parameters.Values;
    internal override IEnumerable<Register> Writes =>
        (Result == null) ? Array.Empty<Register>() : new[] { Result };
    internal override IEnumerable<LoweredBlock> Blocks => new[] { Arguments };


    // Constructors.
    internal LoweredCall(LoweredFunction callee, LoweredBlock arguments, Register? result)
    {
        Callee = callee ?? throw new ArgumentNullException(nameof(callee));
        Arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        if (arguments.Statements.Any(statement => statement is LoweredCall))
        {
            throw new ArgumentException("A call's arguments block holds a call, which would run between the "
                + "parameters being given their values and the call.", nameof(arguments));
        }
        if ((result != null) && !callee.IsReturningValue)
        {
            throw new ArgumentException($"\"{callee.Function}\" returns nothing, so no register is given its "
                + "value.", nameof(result));
        }
        Result = result;
    }
}
