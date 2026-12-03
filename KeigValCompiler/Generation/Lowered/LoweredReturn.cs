using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Leaves the function, giving its caller a value: a register's, a bool being 1 or 0, or a constant. A function
 * returning nothing ends without one. */
internal sealed class LoweredReturn : LoweredStatement
{
    // Internal fields.
    /* The register holding the value, or null for a constant. */
    internal Register? Value { get; private init; }

    /* The value, when there is no register. */
    internal int Constant { get; private init; }

    internal bool IsConstant => Value == null;
    internal override IEnumerable<Register> Reads => (Value == null) ? Array.Empty<Register>() : new[] { Value };
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();


    // Constructors.
    /* A return of a register's value. */
    internal LoweredReturn(Register value)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /* A return of a constant. */
    internal LoweredReturn(int constant)
    {
        Constant = constant;
    }
}
