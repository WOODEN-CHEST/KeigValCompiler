namespace KeigValCompiler.Datapack.NumberProviders;

/* "all_of" and "any_of": whether every term holds, or any one does. The terms are tested in order and the test
 * stops at the first which decides it, as Util.allOf and Util.anyOf do. */
internal sealed class CompositePredicate : ProviderPredicate
{
    // Internal fields.
    internal CompositePredicateKind Kind { get; private init; }
    internal IReadOnlyList<ProviderPredicate> Terms => _terms;


    // Private fields.
    private readonly ProviderPredicate[] _terms;


    // Constructors.
    internal CompositePredicate(CompositePredicateKind kind, IEnumerable<ProviderPredicate> terms)
    {
        ArgumentNullException.ThrowIfNull(terms, nameof(terms));
        Kind = kind;
        _terms = terms.ToArray();
        if (_terms.Length == 0)
        {
            throw new ArgumentException("A composite predicate needs a term.", nameof(terms));
        }
        if (_terms.Contains(null))
        {
            throw new ArgumentNullException(nameof(terms));
        }
    }


    // Internal methods.
    internal override bool Test(EvaluationContext context)
    {
        context.CountNode();
        bool IsAllRequired = Kind == CompositePredicateKind.AllOf;
        foreach (ProviderPredicate Term in _terms)
        {
            if (Term.Test(context) != IsAllRequired)
            {
                return !IsAllRequired;
            }
        }
        return IsAllRequired;
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject((Kind == CompositePredicateKind.AllOf) ? ProviderSyntax.TYPE_ALL_OF
            : ProviderSyntax.TYPE_ANY_OF);
        writer.WriteKey(ProviderSyntax.KEY_TERMS);
        writer.BeginList();
        foreach (ProviderPredicate Term in _terms)
        {
            Term.Write(writer);
        }
        writer.EndList();
        writer.EndObject();
    }
}
