namespace KeigValCompiler.Datapack.NumberProviders;

/* A float number provider of Java 26.3, the float counterpart of IntProvider. The game's floats are IEEE
 * binary32, so every operation here rounds its result to a float at once, as Java does, and C# gives the same
 * bits. */
internal abstract class FloatProvider
{
    // Internal methods.
    internal abstract float Evaluate(EvaluationContext context);

    internal abstract void Write(ProviderWriter writer);

    internal string ToText(ProviderTextFormat format, IProviderNameResolver names)
    {
        ProviderWriter Writer = new(format, names);
        Write(Writer);
        return Writer.ToString();
    }


    // Operators.
    public static implicit operator FloatProvider(float value) => new FloatConstant(value);
}
