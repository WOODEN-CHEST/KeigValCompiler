using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Text;

namespace KeigValCompiler.Datapack.Storage;

/* A string tag holding the identifier of the datapack's build, as the "Stopped" mark holds it, which the resolver
 * gives when the command holding it is written. It is written quoted, as any string is. */
internal sealed class NbtBuildId : NbtValue
{
    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return TextComponentWriter.Quote(names.GetBuildId());
    }
}
