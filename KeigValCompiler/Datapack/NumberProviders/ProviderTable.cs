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

    /* What the game's identifiers may hold besides lowercase ASCII letters and digits, in a namespace and in a
     * path, as Identifier.isValidNamespace and isValidPath have it, and the parts of a path which would lead
     * out of the directory it is in. */
    private const string NAMESPACE_PUNCTUATION = "_.-";
    private const string PATH_PUNCTUATION = "_.-/";
    private const string CURRENT_DIRECTORY = ".";
    private const string PARENT_DIRECTORY = "..";


    // Internal fields.
    internal string DebugName { get; private init; }
    internal Register Index { get; private init; }
    internal abstract int Count { get; }

    /* The directory of a datapack's namespace which the game reads this kind of provider's files from. */
    internal abstract string RegistryDirectory { get; }


    // Constructors.
    protected ProviderTable(string debugName, Register index)
    {
        DebugName = debugName ?? throw new ArgumentNullException(nameof(debugName));
        Index = index ?? throw new ArgumentNullException(nameof(index));
    }


    // Internal methods.
    /* The number provider file, as JSON. */
    internal abstract string ToFileText(IProviderNameResolver names);

    /* Where in a datapack the file goes: data/<namespace>/<registry directory>/<path>.json for the table's
     * identifier <namespace>:<path>, which has to name its namespace, hold only what the game's identifiers
     * may, and have no part of its path which would lead out of the directory. */
    internal string ToFilePath(IProviderNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        string Identifier = names.GetTableIdentifier(this);
        int Separator = Identifier.IndexOf(ProviderSyntax.NAMESPACE_SEPARATOR);
        string Namespace = (Separator < 0) ? string.Empty : Identifier.Substring(0, Separator);
        string Path = Identifier.Substring(Separator + 1);
        bool IsNamespaceValid = (Namespace.Length != 0)
            && Namespace.All(Character => IsIdentifierCharacter(Character, NAMESPACE_PUNCTUATION));
        bool IsPathValid = Path.All(Character => IsIdentifierCharacter(Character, PATH_PUNCTUATION))
            && Path.Split(ProviderSyntax.PATH_SEPARATOR).All(Part => (Part.Length != 0)
                && (Part != CURRENT_DIRECTORY) && (Part != PARENT_DIRECTORY));
        if (!IsNamespaceValid || !IsPathValid)
        {
            throw new ArgumentException($"\"{Identifier}\", the identifier of the table \"{DebugName}\", "
                + "does not name a file the game would read.", nameof(names));
        }
        return string.Join(ProviderSyntax.PATH_SEPARATOR, ProviderSyntax.DATA_DIRECTORY, Namespace,
            RegistryDirectory, Path + ProviderSyntax.FILE_EXTENSION);
    }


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


    // Private methods.
    private static bool IsIdentifierCharacter(char character, string punctuation) =>
        char.IsAsciiDigit(character) || char.IsAsciiLetterLower(character) || punctuation.Contains(character);


    // Inherited methods.
    public override string ToString() => DebugName;
}
