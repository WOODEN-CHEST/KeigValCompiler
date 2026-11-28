namespace KeigValCompiler.Datapack.NumberProviders;

/* "from_float": a float truncated towards zero, through a long, as ContextIntProvider.floatToIntSafe does. It
 * throws for a float that is not finite, and for one whose whole part is outside int's range. */
internal sealed class IntFromFloat : IntProvider
{
    // Static fields.
    /* 2^31. -2^31 is a float and the int range's end, and the float below 2^31 truncates to an int. */
    private const float INT_RANGE_LIMIT = 2147483648f;


    // Internal fields.
    internal FloatProvider Input { get; private init; }


    // Constructors.
    internal IntFromFloat(FloatProvider input)
    {
        Input = input ?? throw new ArgumentNullException(nameof(input));
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        float Value = Input.Evaluate(context);
        if (!float.IsFinite(Value))
        {
            throw new ProviderFailureException($"{Value} is not finite, so it has no int.");
        }
        /* Checked before converting, because C# and Java convert an out of range float differently, and the
         * game throws for it anyway. */
        if ((Value >= INT_RANGE_LIMIT) || (Value < -INT_RANGE_LIMIT))
        {
            throw new ProviderFailureException($"{Value} is outside int's range.");
        }
        return (int)Value;
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_FROM_FLOAT);
        writer.WriteKey(ProviderSyntax.KEY_INPUT);
        Input.Write(writer);
        writer.EndObject();
    }
}
