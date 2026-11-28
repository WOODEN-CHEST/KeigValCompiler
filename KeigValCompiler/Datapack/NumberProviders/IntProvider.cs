namespace KeigValCompiler.Datapack.NumberProviders;

/* An int number provider of Java 26.3: a node of an expression tree which the game evaluates to an int, written
 * inline in a "compute" command or kept in a number provider file. Evaluate gives exactly what the game gives,
 * so that the compiler can work out what a datapack will compute, and throws a ProviderFailureException where
 * the game throws. Only the providers whose results C# can reproduce bit for bit are modelled. */
internal abstract class IntProvider
{
    // Internal methods.
    internal abstract int Evaluate(EvaluationContext context);

    internal abstract void Write(ProviderWriter writer);

    internal string ToText(ProviderTextFormat format, IProviderNameResolver names)
    {
        ProviderWriter Writer = new(format, names);
        Write(Writer);
        return Writer.ToString();
    }


    // Protected methods.
    /* ContextIntProvider.longToIntSafe: a long result has to be an int, or the provider throws. */
    protected static int NarrowToInt(long value)
    {
        if ((value < int.MinValue) || (value > int.MaxValue))
        {
            throw new ProviderFailureException($"{value} is outside int's range.");
        }
        return (int)value;
    }


    // Operators.
    public static implicit operator IntProvider(int value) => new IntConstant(value);
}
