namespace KeigValCompiler.Datapack.NumberProviders;

/* "sub" and "div" of two floats, both evaluated, the left first. Neither throws: a zero divisor gives an
 * infinity or NaN, as IEEE-754 does. */
internal sealed class FloatBinary : FloatProvider
{
    // Internal fields.
    internal FloatBinaryKind Kind { get; private init; }
    internal FloatProvider Left { get; private init; }
    internal FloatProvider Right { get; private init; }


    // Constructors.
    internal FloatBinary(FloatBinaryKind kind, FloatProvider left, FloatProvider right)
    {
        Kind = kind;
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }


    // Internal methods.
    internal override float Evaluate(EvaluationContext context)
    {
        context.CountNode();
        float LeftValue = Left.Evaluate(context);
        float RightValue = Right.Evaluate(context);
        return (Kind == FloatBinaryKind.Subtract) ? (float)(LeftValue - RightValue)
            : (float)(LeftValue / RightValue);
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject((Kind == FloatBinaryKind.Subtract) ? ProviderSyntax.TYPE_SUB
            : ProviderSyntax.TYPE_DIV);
        writer.WriteKey(ProviderSyntax.KEY_LEFT);
        Left.Write(writer);
        writer.WriteKey(ProviderSyntax.KEY_RIGHT);
        Right.Write(writer);
        writer.EndObject();
    }
}
