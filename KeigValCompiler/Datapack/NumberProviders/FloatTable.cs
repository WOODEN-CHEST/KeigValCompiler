namespace KeigValCompiler.Datapack.NumberProviders;

/* A table of float constants, which FloatTableLookup reads. */
internal sealed class FloatTable : ProviderTable
{
    // Internal fields.
    internal IReadOnlyList<float> Entries => _entries;
    internal override int Count => _entries.Length;
    internal override string RegistryDirectory => ProviderSyntax.FLOAT_PROVIDER_DIRECTORY;


    // Private fields.
    private readonly float[] _entries;


    // Constructors.
    internal FloatTable(string debugName, Register index, IEnumerable<float> entries) : base(debugName, index)
    {
        ArgumentNullException.ThrowIfNull(entries, nameof(entries));
        _entries = entries.ToArray();
        if (_entries.Length == 0)
        {
            throw new ArgumentException("A table needs an entry.", nameof(entries));
        }
        if (!_entries.All(float.IsFinite))
        {
            throw new ArgumentException("A table's entries have to be finite to be written.", nameof(entries));
        }
        /* As FloatConstant holds them, which the tree in the table's file is made of. */
        for (int Index = 0; Index < _entries.Length; Index++)
        {
            if (_entries[Index] == 0f)
            {
                _entries[Index] = 0f;
            }
        }
    }


    // Internal methods.
    internal float Lookup(EvaluationContext context) => _entries[FindEntry(context)];

    /* The balanced tree of conditionals which the table's file holds. */
    internal FloatProvider BuildTree() => BuildTree(0, _entries.Length - 1);

    internal override string ToFileText(IProviderNameResolver names) =>
        BuildTree().ToText(ProviderTextFormat.Json, names);


    // Private methods.
    private FloatProvider BuildTree(int first, int last)
    {
        if (first == last)
        {
            return new FloatConstant(_entries[first]);
        }
        int Split = GetSplit(first, last);
        return new FloatConditional(new IntValueCheck(new IntScore(Index), Split, null), BuildTree(Split, last),
            BuildTree(first, Split - 1));
    }
}
