namespace KeigValCompiler.Generation.Lowered;

/* Statements of the intermediate form, in the order they run. */
internal sealed class LoweredBlock
{
    // Internal fields.
    internal List<LoweredStatement> Statements { get; } = new();
}
