namespace KeigValCompiler.Datapack.NumberProviders;

/* "constant", which is written as a plain number, except as a command's whole argument, which would read that
 * as the identifier of a number provider file, so that there it is written as an object with its type. */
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


    // Protected methods.
    protected override void WriteArgument(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_CONSTANT);
        writer.WriteKey(ProviderSyntax.KEY_VALUE);
        writer.WriteInt(Value);
        writer.EndObject();
    }
}
