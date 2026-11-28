namespace KeigValCompiler.Datapack.NumberProviders;

/* A table of int constants, which IntTableLookup reads. */
internal sealed class IntTable : ProviderTable
{
    // Internal fields.
    internal IReadOnlyList<int> Entries => _entries;
    internal override int Count => _entries.Length;
    internal override string RegistryDirectory => ProviderSyntax.INT_PROVIDER_DIRECTORY;


    // Private fields.
    private readonly int[] _entries;


    // Constructors.
    internal IntTable(string debugName, Register index, IEnumerable<int> entries) : base(debugName, index)
    {
        ArgumentNullException.ThrowIfNull(entries, nameof(entries));
        _entries = entries.ToArray();
        if (_entries.Length == 0)
        {
            throw new ArgumentException("A table needs an entry.", nameof(entries));
        }
    }


    // Internal methods.
    internal int Lookup(EvaluationContext context) => _entries[FindEntry(context)];

    /* The balanced tree of conditionals which the table's file holds. */
    internal IntProvider BuildTree() => BuildTree(0, _entries.Length - 1);

    internal override string ToFileText(IProviderNameResolver names) =>
        BuildTree().ToText(ProviderTextFormat.Json, names);


    // Private methods.
    private IntProvider BuildTree(int first, int last)
    {
        if (first == last)
        {
            return new IntConstant(_entries[first]);
        }
        int Split = GetSplit(first, last);
        return new IntConditional(new IntValueCheck(new IntScore(Index), Split, null), BuildTree(Split, last),
            BuildTree(first, Split - 1));
    }
}
