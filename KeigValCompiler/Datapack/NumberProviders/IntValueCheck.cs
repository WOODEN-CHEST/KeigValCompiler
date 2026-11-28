namespace KeigValCompiler.Datapack.NumberProviders;

/* "int_value_check": whether a value lies between a minimum and a maximum, both inclusive, either of which may
 * be left out, and each of which is itself a provider. The game evaluates the value, then the minimum, and the
 * maximum only if the minimum passed. It evaluates each through ContextIntProvider.getInt, which turns an
 * exception into 0, so a failing provider here is silently read as 0; the EvaluationContext records each time
 * it is. */
internal sealed class IntValueCheck : ProviderPredicate
{
    // Internal fields.
    internal IntProvider Value { get; private init; }
    internal IntProvider? Min { get; private init; }
    internal IntProvider? Max { get; private init; }


    // Constructors.
    /* A check with neither bound would pass without evaluating anything, which nothing needs. */
    internal IntValueCheck(IntProvider value, IntProvider? min, IntProvider? max)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
        if ((min == null) && (max == null))
        {
            throw new ArgumentException("A check needs a minimum or a maximum.", nameof(min));
        }
        Min = min;
        Max = max;
    }


    // Internal methods.
    internal override bool Test(EvaluationContext context)
    {
        context.CountNode();
        int Tested = EvaluateSwallowingErrors(Value, context);
        if ((Min != null) && (Tested < EvaluateSwallowingErrors(Min, context)))
        {
            return false;
        }
        if ((Max != null) && (Tested > EvaluateSwallowingErrors(Max, context)))
        {
            return false;
        }
        return true;
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_INT_VALUE_CHECK);
        writer.WriteKey(ProviderSyntax.KEY_VALUE);
        Value.Write(writer);
        writer.WriteKey(ProviderSyntax.KEY_TEST);
        writer.BeginObject();
        if (Min != null)
        {
            writer.WriteKey(ProviderSyntax.KEY_MIN);
            Min.Write(writer);
        }
        if (Max != null)
        {
            writer.WriteKey(ProviderSyntax.KEY_MAX);
            Max.Write(writer);
        }
        writer.EndObject();
        writer.EndObject();
    }


    // Private methods.
    private static int EvaluateSwallowingErrors(IntProvider provider, EvaluationContext context)
    {
        try
        {
            return provider.Evaluate(context);
        }
        catch (ProviderFailureException Error)
        {
            context.RecordSwallowedError(Error);
            return 0;
        }
    }
}
