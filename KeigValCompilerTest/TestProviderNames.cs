using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompilerTest;

/* A fixed stand-in for the name providers, which do not exist yet: each register's score holder is its debug
 * name, every register is in the objective "kgvl", and each table is named after its debug name in the
 * namespace "test". These are the names the research prototype wrote, so that text can be compared with its
 * samples. */
internal sealed class TestProviderNames : IProviderNameResolver
{
    // Static fields.
    internal const string OBJECTIVE = "kgvl";
    internal const string TABLE_NAMESPACE = "test:";


    // Inherited methods.
    public string GetScoreHolder(Register register) => register.DebugName;

    public string GetObjective(Register register) => OBJECTIVE;

    public string GetTableIdentifier(ProviderTable table) => TABLE_NAMESPACE + table.DebugName;
}
