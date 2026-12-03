using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Leaves the function: giving its caller a value, a register's, a bool being 1 or 0, or a constant, or giving none
 * in a function returning nothing. A function returning nothing ends without one at the end of its body. */
internal sealed class LoweredReturn : LoweredStatement
{
    // Internal fields.
    /* The register holding the value, or null for a constant or no value. */
    internal Register? Value { get; private init; }

    /* The value, when it is a constant. */
    internal int Constant { get; private init; }

    /* Whether the function gives its caller a value. */
    internal bool HasValue { get; private init; }

    internal bool IsConstant => HasValue && (Value == null);
    internal override IEnumerable<Register> Reads => (Value == null) ? Array.Empty<Register>() : new[] { Value };
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();


    // Constructors.
    /* A return of a register's value. */
    internal LoweredReturn(Register value)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
        HasValue = true;
    }

    /* A return of a constant. */
    internal LoweredReturn(int constant)
    {
        Constant = constant;
        HasValue = true;
    }

    /* A return of a function returning nothing. */
    internal LoweredReturn()
    {
        HasValue = false;
    }
}
