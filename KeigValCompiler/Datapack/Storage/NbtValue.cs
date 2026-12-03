using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Storage;

/* An NBT value known when compiling, or, as the build's identifier is, when the datapack is written, which a command
 * writes as SNBT, as Java 26.3's parser reads it, naming the keys of its compounds through the resolver. */
internal abstract class NbtValue
{
    // Internal methods.
    internal abstract string Write(IDatapackNameResolver names);
}
