using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Holds when the condition it negates does not. */
internal sealed class LoweredNot : LoweredCondition
{
    // Internal fields.
    internal LoweredCondition Condition { get; private init; }
    internal override IEnumerable<Register> Reads => Condition.Reads;
    internal override bool IsSingleTest => Condition.IsSingleTest;


    // Constructors.
    internal LoweredNot(LoweredCondition condition)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
    }
}
