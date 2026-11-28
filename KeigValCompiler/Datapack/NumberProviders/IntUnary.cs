namespace KeigValCompiler.Datapack.NumberProviders;

/* "negate" and "abs", which are Math.negateExact and Math.absExact, so both throw for MIN_VALUE, whose opposite
 * is not an int. */
internal sealed class IntUnary : IntProvider
{
    // Internal fields.
    internal IntUnaryKind Kind { get; private init; }
    internal IntProvider Input { get; private init; }


    // Constructors.
    internal IntUnary(IntUnaryKind kind, IntProvider input)
    {
        Kind = kind;
        Input = input ?? throw new ArgumentNullException(nameof(input));
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        int Value = Input.Evaluate(context);
        if (Value == int.MinValue)
        {
            throw new ProviderFailureException($"{int.MinValue} has no opposite inside int's range.");
        }
        return Kind switch
        {
            IntUnaryKind.Negate => -Value,
            IntUnaryKind.Absolute => Math.Abs(Value),
            _ => throw new InvalidOperationException($"{Kind} is not a unary provider.")
        };
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(Kind switch
        {
            IntUnaryKind.Negate => ProviderSyntax.TYPE_NEGATE,
            IntUnaryKind.Absolute => ProviderSyntax.TYPE_ABS,
            _ => throw new InvalidOperationException($"{Kind} is not a unary provider.")
        });
        writer.WriteKey(ProviderSyntax.KEY_INPUT);
        Input.Write(writer);
        writer.EndObject();
    }
}
