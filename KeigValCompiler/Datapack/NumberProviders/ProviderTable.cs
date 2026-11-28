namespace KeigValCompiler.Datapack.NumberProviders;

/* A table of constants which a lookup reads at the value of the table's own index register, clamped to the
 * table. In game the table is a number provider file holding a balanced tree of conditionals over the index, so
 * that a lookup costs one comparison for each level of the tree, and a lookup is a reference to the file by its
 * identifier, which an IProviderNameResolver gives. A program assigns the index register, then reads the
 * table. */
internal abstract class ProviderTable
{
    // Static fields.
    /* The nodes on each level of the tree which the game evaluates: a conditional, its int_value_check, the
     * index's score and the bound. */
    private const int NODES_PER_LEVEL = 4;


    // Internal fields.
    internal string DebugName { get; private init; }
    internal Register Index { get; private init; }
    internal abstract int Count { get; }


    // Constructors.
    protected ProviderTable(string debugName, Register index)
    {
        DebugName = debugName ?? throw new ArgumentNullException(nameof(debugName));
        Index = index ?? throw new ArgumentNullException(nameof(index));
    }


    // Internal methods.
    /* The number provider file, as JSON. */
    internal abstract string ToFileText(IProviderNameResolver names);


    // Protected methods.
    /* Which entry a lookup reads, found by going down the same tree the file holds, and counting the nodes the
     * game would evaluate on the way. An index past either end reaches the entry at that end. */
    protected int FindEntry(EvaluationContext context)
    {
        int IndexValue = context.Read(Index);
        int First = 0;
        int Last = Count - 1;
        while (First < Last)
        {
            context.CountNodes(NODES_PER_LEVEL);
            int Split = GetSplit(First, Last);
            if (IndexValue >= Split)
            {
                First = Split;
            }
            else
            {
                Last = Split - 1;
            }
        }
        context.CountNode();
        return First;
    }

    /* Where the tree over the entries from first to last divides them: an index at or above this goes to the
     * upper part, the larger one when they cannot be equal. */
    protected static int GetSplit(int first, int last) => first + ((last - first + 1) / 2);


    // Inherited methods.
    public override string ToString() => DebugName;
}
