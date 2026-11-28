namespace KeigValCompiler.Datapack.NumberProviders;

/* "inverted": whether a predicate does not hold. */
internal sealed class InvertedPredicate : ProviderPredicate
{
    // Internal fields.
    internal ProviderPredicate Term { get; private init; }


    // Constructors.
    internal InvertedPredicate(ProviderPredicate term)
    {
        Term = term ?? throw new ArgumentNullException(nameof(term));
    }


    // Internal methods.
    internal override bool Test(EvaluationContext context)
    {
        context.CountNode();
        return !Term.Test(context);
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_INVERTED);
        writer.WriteKey(ProviderSyntax.KEY_TERM);
        Term.Write(writer);
        writer.EndObject();
    }
}
