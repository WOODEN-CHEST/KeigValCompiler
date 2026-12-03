using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* Holds when a register's value lies from the lowest to the highest value given, both included. A range is never
 * empty, so the lowest is never above the highest; int.MinValue as the lowest, or int.MaxValue as the highest,
 * leaves that side open. */
internal sealed class LoweredRangeTest : LoweredCondition
{
    // Internal fields.
    internal Register Register { get; private init; }
    internal int Min { get; private init; }
    internal int Max { get; private init; }
    internal override IEnumerable<Register> Reads => new[] { Register };
    internal override bool IsSingleTest => true;


    // Constructors.
    internal LoweredRangeTest(Register register, int min, int max)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
        if (min > max)
        {
            throw new ArgumentException($"The range from {min} to {max} is empty.", nameof(max));
        }
        Min = min;
        Max = max;
    }
}
