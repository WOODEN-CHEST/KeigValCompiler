using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The two registers a decimal is kept in, its mantissa's and its exponent's, named "<name>.m" and "<name>.e"
 * for messages. */
internal sealed class DecimalRegisters
{
    // Static fields.
    private const string MANTISSA_SUFFIX = ".m";
    private const string EXPONENT_SUFFIX = ".e";


    // Internal fields.
    internal Register Mantissa { get; private init; }
    internal Register Exponent { get; private init; }


    // Constructors.
    internal DecimalRegisters(string debugName)
    {
        ArgumentNullException.ThrowIfNull(debugName, nameof(debugName));
        Mantissa = new(debugName + MANTISSA_SUFFIX);
        Exponent = new(debugName + EXPONENT_SUFFIX);
    }


    // Internal methods.
    /* The decimal these registers hold, read as an operand. */
    internal DecimalOperand ToOperand() => new(Providers.Score(Mantissa), Providers.Score(Exponent));
}
