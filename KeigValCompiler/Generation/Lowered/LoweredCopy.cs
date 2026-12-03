using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Copies one register's value into another, which reads the source and gives the target a value. */
internal sealed class LoweredCopy : LoweredStatement
{
    // Internal fields.
    internal Register Target { get; private init; }
    internal Register Source { get; private init; }
    internal override IEnumerable<Register> Reads => new[] { Source };
    internal override IEnumerable<Register> Writes => new[] { Target };


    // Constructors.
    internal LoweredCopy(Register target, Register source)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Source = source ?? throw new ArgumentNullException(nameof(source));
        if (ReferenceEquals(target, source))
        {
            throw new ArgumentException($"The register \"{target}\" is copied into itself, which does nothing.",
                nameof(source));
        }
    }
}
