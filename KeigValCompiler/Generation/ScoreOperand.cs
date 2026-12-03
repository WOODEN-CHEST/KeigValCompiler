using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation;

/* A value lowered into the intermediate form, as what reads it takes it: a constant, or the register holding it,
 * a bool being 1 for true and 0 for false. A register which is a variable's holds the value only until the
 * variable is next given one, so it is read before then. */
internal sealed class ScoreOperand
{
    // Internal fields.
    /* The constant, when there is no register. */
    internal int Constant { get; private init; }

    /* The register holding the value, or null for a constant. */
    internal Register? Register { get; private init; }

    internal bool IsConstant => Register == null;


    // Constructors.
    private ScoreOperand(int constant, Register? register)
    {
        Constant = constant;
        Register = register;
    }


    // Internal static methods.
    internal static ScoreOperand FromConstant(int constant) => new(constant, null);

    internal static ScoreOperand FromRegister(Register register)
    {
        return new(0, register ?? throw new ArgumentNullException(nameof(register)));
    }
}
