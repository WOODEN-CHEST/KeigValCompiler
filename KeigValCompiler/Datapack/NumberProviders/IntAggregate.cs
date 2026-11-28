namespace KeigValCompiler.Datapack.NumberProviders;

/* "add", "mul", "avg", "min" and "max" over a list of inputs, every one evaluated, in order. The game sums and
 * multiplies in a long, so a partial result may leave int's range as long as the result is back inside it, and
 * a product past a long's range wraps silently, as Java's does. "avg" truncates the long sum divided by the
 * count. */
internal sealed class IntAggregate : IntProvider
{
    // Internal fields.
    internal IntAggregateKind Kind { get; private init; }
    internal IReadOnlyList<IntProvider> Inputs => _inputs;


    // Private fields.
    private readonly IntProvider[] _inputs;


    // Constructors.
    internal IntAggregate(IntAggregateKind kind, IEnumerable<IntProvider> inputs)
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
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        return Kind switch
        {
            IntAggregateKind.Add => NarrowToInt(Sum(context)),
            IntAggregateKind.Multiply => NarrowToInt(MultiplyAll(context)),
            IntAggregateKind.Average => NarrowToInt(Sum(context) / _inputs.Length),
            IntAggregateKind.Minimum => FindMinimum(context),
            IntAggregateKind.Maximum => FindMaximum(context),
            _ => throw new InvalidOperationException($"{Kind} is not an aggregate.")
        };
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(GetTypeName(Kind));
        writer.WriteKey(ProviderSyntax.KEY_INPUTS);
        writer.BeginList();
        foreach (IntProvider Input in _inputs)
        {
            Input.Write(writer);
        }
        writer.EndList();
        writer.EndObject();
    }


    // Private methods.
    private long Sum(EvaluationContext context)
    {
        long Total = 0L;
        foreach (IntProvider Input in _inputs)
        {
            Total += Input.Evaluate(context);
        }
        return Total;
    }

    private long MultiplyAll(EvaluationContext context)
    {
        long Product = 1L;
        foreach (IntProvider Input in _inputs)
        {
            Product = unchecked(Product * Input.Evaluate(context));
        }
        return Product;
    }

    private int FindMinimum(EvaluationContext context)
    {
        int Minimum = int.MaxValue;
        foreach (IntProvider Input in _inputs)
        {
            Minimum = Math.Min(Minimum, Input.Evaluate(context));
        }
        return Minimum;
    }

    private int FindMaximum(EvaluationContext context)
    {
        int Maximum = int.MinValue;
        foreach (IntProvider Input in _inputs)
        {
            Maximum = Math.Max(Maximum, Input.Evaluate(context));
        }
        return Maximum;
    }

    private static string GetTypeName(IntAggregateKind kind)
    {
        return kind switch
        {
            IntAggregateKind.Add => ProviderSyntax.TYPE_ADD,
            IntAggregateKind.Multiply => ProviderSyntax.TYPE_MUL,
            IntAggregateKind.Average => ProviderSyntax.TYPE_AVG,
            IntAggregateKind.Minimum => ProviderSyntax.TYPE_MIN,
            IntAggregateKind.Maximum => ProviderSyntax.TYPE_MAX,
            _ => throw new InvalidOperationException($"{kind} is not an aggregate.")
        };
    }
}
