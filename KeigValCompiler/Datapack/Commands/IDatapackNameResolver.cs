using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Commands;

/* Gives the datapack names that commands are written with, and the number providers in them. Names are given once
 * the datapack's model is complete, when it is written, so that nothing building or changing the model deals with
 * names; nothing that builds commands may choose one itself. */
internal interface IDatapackNameResolver : IProviderNameResolver
{
    // Methods.
    /* The identifier a function of the datapack is called by. */
    string GetFunctionName(DatapackFunction function);

    /* The identifier of the storage the datapack keeps its data in. */
    string GetMainStorage();

    /* The name of a key of the main storage, as written in an NBT path, in SNBT or as a macro argument's name: a
     * fixed key's own, or one given to a generated key, the same each time it is asked. */
    string GetStorageKey(StorageKey key);

    /* The name of a key at the root of the main storage, where a place's path starts. It is the name GetStorageKey
     * gives, asked for apart so that a resolver can tell which roots a datapack uses. */
    string GetStorageRoot(StorageKey root);

    /* The identifier of the datapack's build, which the "Stopped" mark holds: the same for the same files written,
     * and another for any change to any of them, as spec/exceptions.md describes it. */
    string GetBuildId();
}
