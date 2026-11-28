namespace KeigValCompiler.Datapack.NumberProviders;

/* "conditional": one of two providers, chosen by a predicate. Only the chosen one is evaluated, so the other
 * may be one which would fail. */
internal sealed class IntConditional : IntProvider
{
    // Internal fields.
    internal ProviderPredicate Condition { get; private init; }
    internal IntProvider OnTrue { get; private init; }
    internal IntProvider OnFalse { get; private init; }


    // Constructors.
    internal IntConditional(ProviderPredicate condition, IntProvider onTrue, IntProvider onFalse)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        OnTrue = onTrue ?? throw new ArgumentNullException(nameof(onTrue));
        OnFalse = onFalse ?? throw new ArgumentNullException(nameof(onFalse));
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        return Condition.Test(context) ? OnTrue.Evaluate(context) : OnFalse.Evaluate(context);
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_CONDITIONAL);
        writer.WriteKey(ProviderSyntax.KEY_CONDITION);
        Condition.Write(writer);
        writer.WriteKey(ProviderSyntax.KEY_ON_TRUE);
        OnTrue.Write(writer);
        writer.WriteKey(ProviderSyntax.KEY_ON_FALSE);
        OnFalse.Write(writer);
        writer.EndObject();
    }
}
