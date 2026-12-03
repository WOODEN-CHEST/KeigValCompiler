using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* "target op= source" between two registers, which reads both and gives the target the result. A constant an
 * operation needs is the source as a register of the program's ConstantPool. */
internal sealed class LoweredOperation : LoweredStatement
{
    // Internal fields.
    internal Register Target { get; private init; }
    internal LoweredOperator Operator { get; private init; }
    internal Register Source { get; private init; }
    internal override IEnumerable<Register> Reads => new[] { Target, Source };
    internal override IEnumerable<Register> Writes => new[] { Target };


    // Constructors.
    internal LoweredOperation(Register target, LoweredOperator loweredOperator, Register source)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Operator = loweredOperator;
        Source = source ?? throw new ArgumentNullException(nameof(source));
    }
}
