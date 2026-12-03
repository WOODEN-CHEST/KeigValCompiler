using System.Globalization;
using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* The constants a program's operations need as scores, as in "*= <31>", each held by a register of its own which
 * the load operation's start function sets, as spec/runtime.md's "Constants" describes: one register for each
 * value, made when first asked for, which nothing else gives a value. */
internal sealed class ConstantPool
{
    // Static fields.
    private const string DEBUG_NAME_PREFIX = "constant ";


    // Internal fields.
    /* Each constant with its register, in the order they were first asked for. */
    internal IReadOnlyList<(int Value, Register Register)> Constants => _constants;


    // Private fields.
    private readonly List<(int Value, Register Register)> _constants = new();
    private readonly Dictionary<int, Register> _registers = new();


    // Internal methods.
    /* The register holding a constant. */
    internal Register GetRegister(int value)
    {
        if (!_registers.TryGetValue(value, out Register? Holder))
        {
            Holder = new(DEBUG_NAME_PREFIX + value.ToString(CultureInfo.InvariantCulture));
            _registers.Add(value, Holder);
            _constants.Add((value, Holder));
        }
        return Holder;
    }
}
