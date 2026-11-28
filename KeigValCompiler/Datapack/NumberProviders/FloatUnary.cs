namespace KeigValCompiler.Datapack.NumberProviders;

/* "sqrt", "floor" and "truncate" of a float, each worked out in double and rounded back to a float, as the game
 * does: Mth.sqrt is (float)Math.sqrt, which rounds correctly, and "truncate" is the floor of a value above zero
 * and the ceiling of any other. Floor and truncate are exact. */
internal sealed class FloatUnary : FloatProvider
{
    // Internal fields.
    internal FloatUnaryKind Kind { get; private init; }
    internal FloatProvider Input { get; private init; }


    // Constructors.
    internal FloatUnary(FloatUnaryKind kind, FloatProvider input)
    {
        Kind = kind;
        Input = input ?? throw new ArgumentNullException(nameof(input));
    }


    // Internal methods.
    internal override float Evaluate(EvaluationContext context)
    {
        context.CountNode();
        float Value = Input.Evaluate(context);
        return Kind switch
        {
            FloatUnaryKind.SquareRoot => (float)Math.Sqrt(Value),
            FloatUnaryKind.Floor => (float)Math.Floor((double)Value),
            FloatUnaryKind.Truncate => (Value > 0f) ? (float)Math.Floor((double)Value)
                : (float)Math.Ceiling((double)Value),
            _ => throw new InvalidOperationException($"{Kind} is not a unary provider.")
        };
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(Kind switch
        {
            FloatUnaryKind.SquareRoot => ProviderSyntax.TYPE_SQRT,
            FloatUnaryKind.Floor => ProviderSyntax.TYPE_FLOOR,
            FloatUnaryKind.Truncate => ProviderSyntax.TYPE_TRUNCATE,
            _ => throw new InvalidOperationException($"{Kind} is not a unary provider.")
        });
        writer.WriteKey(ProviderSyntax.KEY_INPUT);
        Input.Write(writer);
        writer.EndObject();
    }
}
