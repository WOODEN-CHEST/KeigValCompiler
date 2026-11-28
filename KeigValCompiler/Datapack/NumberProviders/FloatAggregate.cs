namespace KeigValCompiler.Datapack.NumberProviders;

/* "add" and "mul" over a list of floats, folded from the left in float, starting from 0 and from 1, every
 * partial result rounded to a float. Starting from 0 makes a sum of negative zeros a positive zero, as in
 * game. */
internal sealed class FloatAggregate : FloatProvider
{
    // Internal fields.
    internal FloatAggregateKind Kind { get; private init; }
    internal IReadOnlyList<FloatProvider> Inputs => _inputs;


    // Private fields.
    private readonly FloatProvider[] _inputs;


    // Constructors.
    internal FloatAggregate(FloatAggregateKind kind, IEnumerable<FloatProvider> inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs, nameof(inputs));
        Kind = kind;
        _inputs = inputs.ToArray();
        if (_inputs.Length == 0)
        {
            throw new ArgumentException("An aggregate needs an input.", nameof(inputs));
        }
        if (_inputs.Contains(null))
        {
            throw new ArgumentNullException(nameof(inputs));
        }
    }


    // Internal methods.
    internal override float Evaluate(EvaluationContext context)
    {
        context.CountNode();
        if (Kind == FloatAggregateKind.Add)
        {
            float Sum = 0f;
            foreach (FloatProvider Input in _inputs)
            {
                Sum = (float)(Sum + Input.Evaluate(context));
            }
            return Sum;
        }

        float Product = 1f;
        foreach (FloatProvider Input in _inputs)
        {
            Product = (float)(Product * Input.Evaluate(context));
        }
        return Product;
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject((Kind == FloatAggregateKind.Add) ? ProviderSyntax.TYPE_ADD
            : ProviderSyntax.TYPE_MUL);
        writer.WriteKey(ProviderSyntax.KEY_INPUTS);
        writer.BeginList();
        foreach (FloatProvider Input in _inputs)
        {
            Input.Write(writer);
        }
        writer.EndList();
        writer.EndObject();
    }
}
