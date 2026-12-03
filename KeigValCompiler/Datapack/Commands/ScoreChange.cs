namespace KeigValCompiler.Datapack.Commands;

/* How "scoreboard players" changes a score by a number: setting it to the number, or adding or removing the
 * number, which wraps around. */
internal enum ScoreChange
{
    Set,
    Add,
    Remove
}
