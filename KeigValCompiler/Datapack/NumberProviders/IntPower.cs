namespace KeigValCompiler.Datapack.NumberProviders;

/* "pow": the base to the power of the exponent, both evaluated, the base first. The game refuses 0 to the power
 * of 0 itself, then calls Math.powExact, which throws for a negative exponent and for a result outside int's
 * range. */
internal sealed class IntPower : IntProvider
{
    // Internal fields.
    internal IntProvider Base { get; private init; }
    internal IntProvider Exponent { get; private init; }


    // Constructors.
    internal IntPower(IntProvider numberBase, IntProvider exponent)
    {
        Base = numberBase ?? throw new ArgumentNullException(nameof(numberBase));
        Exponent = exponent ?? throw new ArgumentNullException(nameof(exponent));
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        int BaseValue = Base.Evaluate(context);
        int ExponentValue = Exponent.Evaluate(context);
        if ((BaseValue == 0) && (ExponentValue == 0))
        {
            throw new ProviderFailureException("0 to the power of 0 is undefined.");
        }
        if (ExponentValue < 0)
        {
            throw new ProviderFailureException($"{BaseValue} is raised to the negative power {ExponentValue}.");
        }

        /* Only these bases can be raised far without overflowing, and every other one overflows within 31
         * multiplications, so the loop below stays short. */
        if ((ExponentValue == 0) || (BaseValue == 1))
        {
            return 1;
        }
        if (BaseValue == 0)
        {
            return 0;
        }
        if (BaseValue == -1)
        {
            return ((ExponentValue % 2) == 0) ? 1 : -1;
        }

        long Result = 1L;
        for (int Step = 0; Step < ExponentValue; Step++)
        {
            Result = NarrowToInt(Result * BaseValue);
        }
        return (int)Result;
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_POW);
        writer.WriteKey(ProviderSyntax.KEY_BASE);
        Base.Write(writer);
        writer.WriteKey(ProviderSyntax.KEY_EXPONENT);
        Exponent.Write(writer);
        writer.EndObject();
    }
}
