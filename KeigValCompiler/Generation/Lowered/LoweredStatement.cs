namespace KeigValCompiler.Generation.Lowered;

/* A statement of a function lowered into the intermediate form, which works on registers, each a score: setting
 * one to a constant, copying one into another, adding a constant to one, an operation between two, setting one
 * to the truth of a condition, or sending a message. Each names every register it reads and every one it gives a
 * value, so that what reads the form sees every use of a register. */
internal abstract class LoweredStatement
{
}
