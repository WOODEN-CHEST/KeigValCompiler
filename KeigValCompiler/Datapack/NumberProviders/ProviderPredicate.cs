namespace KeigValCompiler.Datapack.NumberProviders;

/* A predicate, the condition of a conditional provider or of a loop. Test gives what the game gives. Where a
 * provider inside it fails, the game reads 0 instead, and the EvaluationContext records that it did. */
internal abstract class ProviderPredicate
{
    // Internal methods.
    internal abstract bool Test(EvaluationContext context);

    internal abstract void Write(ProviderWriter writer);

    internal string ToText(ProviderTextFormat format, IProviderNameResolver names)
    {
        ProviderWriter Writer = new(format, names);
        Write(Writer);
        return Writer.ToString();
    }
}
