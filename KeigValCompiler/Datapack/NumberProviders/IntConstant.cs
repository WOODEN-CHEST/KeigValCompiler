namespace KeigValCompiler.Datapack.NumberProviders;

/* "constant", which is written as a plain number. */
internal sealed class IntConstant : IntProvider
{
    // Internal fields.
    internal int Value { get; private init; }


    // Constructors.
    internal IntConstant(int value)
    {
        Value = value;
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        return Value;
    }

    internal override void Write(ProviderWriter writer) => writer.WriteInt(Value);
}
