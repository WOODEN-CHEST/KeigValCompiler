using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Sets a register to whether a condition holds, 1 when it does and 0 when it does not, as a bool is kept, after
 * reading the registers the condition reads. A condition which is not a single test is worked out a test at a
 * time, on the way giving the target a value, so the target is never among the registers it reads. */
internal sealed class LoweredSetCondition : LoweredStatement
{
    // Internal fields.
    internal Register Target { get; private init; }
    internal LoweredCondition Condition { get; private init; }
    internal override IEnumerable<Register> Reads => Condition.Reads;
    internal override IEnumerable<Register> Writes => new[] { Target };


    // Constructors.
    internal LoweredSetCondition(Register target, LoweredCondition condition)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        if (!condition.IsSingleTest && condition.Reads.Contains(target, ReferenceEqualityComparer.Instance))
        {
            throw new ArgumentException($"The register \"{target}\" is set to the truth of a condition which is "
                + "not a single test, and reads it.", nameof(condition));
        }
    }
}
