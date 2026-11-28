namespace KeigValCompiler.Datapack.NumberProviders;

/* A float table's entry at the value of its index register, clamped to the table. In game it is a reference to
 * the table's file, and evaluates the tree the file holds. */
internal sealed class FloatTableLookup : FloatProvider
{
    // Internal fields.
    internal FloatTable Table { get; private init; }


    // Constructors.
    internal FloatTableLookup(FloatTable table)
    {
        Table = table ?? throw new ArgumentNullException(nameof(table));
    }


    // Internal methods.
    internal override float Evaluate(EvaluationContext context) => Table.Lookup(context);

    internal override void Write(ProviderWriter writer) =>
        writer.WriteQuotedText(writer.Names.GetTableIdentifier(Table));
}
