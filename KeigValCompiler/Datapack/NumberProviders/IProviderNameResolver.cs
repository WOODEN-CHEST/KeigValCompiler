namespace KeigValCompiler.Datapack.NumberProviders;

/* Gives the datapack names that providers are written with: the score holder and the objective of each
 * register, and the identifier of each table, which names its number provider file. Those names will come from
 * the name providers that spec/naming.md describes, and nothing that builds providers may choose one itself. */
internal interface IProviderNameResolver
{
    // Methods.
    string GetScoreHolder(Register register);
    string GetObjective(Register register);
    string GetTableIdentifier(ProviderTable table);
}
