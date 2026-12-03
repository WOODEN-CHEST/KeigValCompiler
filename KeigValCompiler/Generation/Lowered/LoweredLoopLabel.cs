namespace KeigValCompiler.Generation.Lowered;

/* A loop of the intermediate form as the "break" and "continue" statements in its body name it, which the loop
 * shares with them. It is made before the loop's body is lowered, so that a jump in the body can name the loop
 * whose statement does not exist yet. */
internal sealed class LoweredLoopLabel
{
}
