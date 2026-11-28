namespace KeigValCompiler.Datapack.NumberProviders;

/* A score that providers read and programs assign: a score holder's value in an objective in game, and an entry
 * of an EvaluationContext when the compiler evaluates. A register is only an identity, with a name for
 * messages; the score holder and the objective it is written as are an IProviderNameResolver's to give. */
internal sealed class Register
{
    // Static fields.
    private static int _createdCount;


    // Internal fields.
    internal string DebugName { get; private init; }

    /* A number no other register has, which an EvaluationContext keeps the value under. */
    internal int Index { get; private init; }


    // Constructors.
    internal Register(string debugName)
    {
        DebugName = debugName ?? throw new ArgumentNullException(nameof(debugName));
        Index = Interlocked.Increment(ref _createdCount) - 1;
    }


    // Inherited methods.
    public override string ToString() => DebugName;
}
