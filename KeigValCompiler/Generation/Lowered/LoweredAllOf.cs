using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Holds when each of two or more conditions does. */
internal sealed class LoweredAllOf : LoweredCondition
{
    // Internal fields.
    internal IReadOnlyList<LoweredCondition> Conditions { get; private init; }
    internal override IEnumerable<Register> Reads => Conditions.SelectMany(condition => condition.Reads);
    internal override bool IsSingleTest => false;


    // Constructors.
    internal LoweredAllOf(IEnumerable<LoweredCondition> conditions)
    {
        Conditions = CheckOperands(conditions, nameof(conditions));
    }
}
