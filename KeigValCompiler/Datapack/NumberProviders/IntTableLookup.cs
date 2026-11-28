namespace KeigValCompiler.Datapack.NumberProviders;

/* An int table's entry at the value of its index register, clamped to the table. In game it is a reference to
 * the table's file, and evaluates the tree the file holds. It is written as the file's identifier: quoted
 * inside a tree, and bare as a command's whole argument, which reads a quoted one as a string rather than as
 * a reference. */
internal sealed class IntTableLookup : IntProvider
{
    // Internal fields.
    internal IntTable Table { get; private init; }


    // Constructors.
    internal IntTableLookup(IntTable table)
    {
        Table = table ?? throw new ArgumentNullException(nameof(table));
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context) => Table.Lookup(context);

    internal override void Write(ProviderWriter writer) =>
        writer.WriteQuotedText(writer.Names.GetTableIdentifier(Table));


    // Protected methods.
    protected override void WriteArgument(ProviderWriter writer) =>
        writer.WriteReference(writer.Names.GetTableIdentifier(Table));
}
