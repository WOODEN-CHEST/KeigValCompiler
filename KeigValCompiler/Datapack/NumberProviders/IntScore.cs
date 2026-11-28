namespace KeigValCompiler.Datapack.NumberProviders;

/* "score": a register's value, read from its fixed score holder in its objective. The game reads an unset score
 * as the provider's fallback, 0 when none is given, but a program which reads a register it never set is
 * broken, so the evaluation throws instead. */
internal sealed class IntScore : IntProvider
{
    // Internal fields.
    internal Register Register { get; private init; }


    // Constructors.
    internal IntScore(Register register)
    {
        Register = register ?? throw new ArgumentNullException(nameof(register));
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        return context.Read(Register);
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(ProviderSyntax.TYPE_SCORE);
        writer.WriteKey(ProviderSyntax.KEY_TARGET);
        writer.BeginTypedObject(ProviderSyntax.TYPE_FIXED);
        writer.WriteKey(ProviderSyntax.KEY_NAME);
        writer.WriteQuotedText(writer.Names.GetScoreHolder(Register));
        writer.EndObject();
        writer.WriteKey(ProviderSyntax.KEY_SCORE);
        writer.WriteText(writer.Names.GetObjective(Register));
        writer.EndObject();
    }
}
