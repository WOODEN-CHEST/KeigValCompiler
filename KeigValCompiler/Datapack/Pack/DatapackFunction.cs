using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Pack;

/* A function of the datapack: the commands of one .mcfunction file, in the order they run. It has no name of its
 * own until the datapack is written, when a name provider gives it one, so that functions can be made, merged and
 * dropped freely before then. Where it came from is kept, for what reads the model, such as the tests. */
internal sealed class DatapackFunction
{
    // Internal fields.
    internal List<DatapackCommand> Commands { get; } = new();

    /* What the function was made from, as messages and the tests name it, such as a KGVL function's name. */
    internal string Origin { get; private init; }


    // Constructors.
    internal DatapackFunction(string origin)
    {
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
    }
}
