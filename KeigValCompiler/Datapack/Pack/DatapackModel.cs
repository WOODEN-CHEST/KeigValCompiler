namespace KeigValCompiler.Datapack.Pack;

/* A datapack, as a model the backend builds and later steps may rewrite before it is written: its functions, and
 * those the game's load and tick tags run, in order. Only what the code needs is in it, so a pack whose Main
 * function only sends a message is that function and the load tag. */
internal sealed class DatapackModel
{
    // Internal fields.
    internal List<DatapackFunction> Functions { get; } = new();
    internal List<DatapackFunction> LoadFunctions { get; } = new();
    internal List<DatapackFunction> TickFunctions { get; } = new();
}
