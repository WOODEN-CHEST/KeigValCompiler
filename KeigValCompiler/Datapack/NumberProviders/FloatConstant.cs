namespace KeigValCompiler.Datapack.NumberProviders;

/* "constant", which is written as a plain number, with SNBT's float suffix. A negative zero is held as zero:
 * the game reads "-0.0f" in SNBT as zero, since FloatTag.valueOf gives its cached zero for anything equal to
 * 0. */
internal sealed class FloatConstant : FloatProvider
{
    // Internal fields.
    internal float Value { get; private init; }


    // Constructors.
    internal FloatConstant(float value)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentException($"{value} has no SNBT or JSON form.", nameof(value));
        }
        Value = (value == 0f) ? 0f : value;
    }


    // Internal methods.
    internal override float Evaluate(EvaluationContext context)
    {
        context.CountNode();
        return Value;
    }

    internal override void Write(ProviderWriter writer) => writer.WriteFloat(Value);
}
