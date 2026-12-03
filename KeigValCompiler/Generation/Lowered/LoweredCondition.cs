using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* A condition of the intermediate form, which tests registers without changing any: a register compared with
 * another, a register's value in a range of constants, or the negation, all-of or any-of of conditions. A single
 * test is a comparison, a range, or the negation of one, which one clause of an "execute" tests. */
internal abstract class LoweredCondition
{
    // Static fields.
    private const int MIN_OPERAND_COUNT = 2;


    // Internal fields.
    /* Every register the condition reads, in the order it names them, a register named twice included twice. */
    internal abstract IEnumerable<Register> Reads { get; }

    internal abstract bool IsSingleTest { get; }


    // Protected static methods.
    /* The conditions all-of or any-of is made of, which are two or more, none of them null. */
    protected static LoweredCondition[] CheckOperands(IEnumerable<LoweredCondition> conditions, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(conditions, parameterName);
        LoweredCondition[] Operands = conditions.ToArray();
        if (Operands.Contains(null))
        {
            throw new ArgumentNullException(parameterName);
        }
        if (Operands.Length < MIN_OPERAND_COUNT)
        {
            throw new ArgumentException($"All-of and any-of are made of at least {MIN_OPERAND_COUNT} conditions, "
                + $"and {Operands.Length} are given.", parameterName);
        }
        return Operands;
    }
}
