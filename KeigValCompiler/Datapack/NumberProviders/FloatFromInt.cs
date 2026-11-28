namespace KeigValCompiler.Datapack.NumberProviders;

/* "from_int": an int as the nearest float, ties to even, which is exact up to 2^24. */
internal sealed class FloatFromInt : FloatProvider
{
    // Internal fields.
    internal IntProvider Input { get; private init; }


    // Constructors.
    internal FloatFromInt(IntProvider input)
    {
        Input = input ?? throw new ArgumentNullException(nameof(input));
    }


    // Internal methods.
    internal override float Evaluate(EvaluationContext context)
    {
        context.CountNode();
        return (float)Input.Evaluate(context);
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_FROM_INT);
        writer.WriteKey(ProviderSyntax.KEY_INPUT);
        Input.Write(writer);
        writer.EndObject();
    }
}
