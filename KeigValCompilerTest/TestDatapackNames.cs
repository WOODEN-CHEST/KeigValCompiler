using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompilerTest;

/* Fixed names, the same each time, so that a test can compare commands with exact text: each function is
 * "test:<its origin>", or "test_admin:<its name>" for an admin function, each register is the score of "#kgvl" in
 * the objective named as the register is, the main storage is "test:main", each generated key of it is named as
 * it is, each table is named after it in the namespace "test", and the build's identifier is BUILD_ID. Each is a
 * name the game reads, as long as what it is made from is one. */
internal sealed class TestDatapackNames : IDatapackNameResolver
{
    // Static fields.
    internal const string FUNCTION_NAMESPACE = "test:";
    internal const string ADMIN_NAMESPACE = "test_admin:";
    internal const string SCORE_HOLDER = "#kgvl";
    internal const string MAIN_STORAGE = "test:main";
    internal const string TABLE_NAMESPACE = "test:";
    internal const string BUILD_ID = "0123456789abcdef";


    // Inherited methods.
    public string GetFunctionName(DatapackFunction function)
    {
        return (function.AdminName != null) ? ADMIN_NAMESPACE + function.AdminName
            : FUNCTION_NAMESPACE + function.Origin;
    }

    public string GetScoreHolder(Register register) => SCORE_HOLDER;

    public string GetObjective(Register register) => register.DebugName;

    public string GetTableIdentifier(ProviderTable table) => TABLE_NAMESPACE + table.DebugName;

    public string GetMainStorage() => MAIN_STORAGE;

    public string GetStorageKey(StorageKey key) => key.FixedName ?? key.DebugName;

    public string GetStorageRoot(StorageKey root) => GetStorageKey(root);

    public string GetBuildId() => BUILD_ID;
}
