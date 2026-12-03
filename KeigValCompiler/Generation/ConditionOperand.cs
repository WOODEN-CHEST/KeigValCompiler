using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Generation.Lowered;

namespace KeigValCompiler.Generation;

/* A bool lowered into the intermediate form as a condition: a constant, or a test of registers, which holds only
 * until a register it reads is next given a value. When the test is that a register holding a bool, as 1 or 0,
 * holds 1, that register is the holder, which holds the value as it is. */
internal sealed class ConditionOperand
{
    // Internal fields.
    /* The constant, when there is no test. */
    internal bool Constant { get; private init; }

    /* The test, or null for a constant. */
    internal LoweredCondition? Test { get; private init; }

    /* The register holding the bool the test reads, or null when the test is anything else. */
    internal Register? Holder { get; private init; }

    internal bool IsConstant => Test == null;


    // Constructors.
    private ConditionOperand(bool constant, LoweredCondition? test, Register? holder)
    {
        Constant = constant;
        Test = test;
        Holder = holder;
    }


    // Internal static methods.
    internal static ConditionOperand FromConstant(bool constant) => new(constant, null, null);

    internal static ConditionOperand FromTest(LoweredCondition test)
    {
        return new(false, test ?? throw new ArgumentNullException(nameof(test)), null);
    }

    /* The bool a register holds, as 1 or 0. */
    internal static ConditionOperand FromHolder(Register holder)
    {
        ArgumentNullException.ThrowIfNull(holder, nameof(holder));
        return new(false, new LoweredRangeTest(holder, 1, 1), holder);
    }
}
