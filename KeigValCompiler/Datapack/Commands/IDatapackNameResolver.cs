using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* Gives the datapack names that commands are written with. Names are given once the datapack's model is complete,
 * when it is written, so that nothing building or changing the model deals with names; nothing that builds commands
 * may choose one itself. */
internal interface IDatapackNameResolver
{
    // Methods.
    /* The identifier a function of the datapack is called by. */
    string GetFunctionName(DatapackFunction function);
}
