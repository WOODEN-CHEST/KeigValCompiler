using KeigValCompiler.Datapack.Text;

namespace KeigValCompiler.Generation;

/* A string known when compiling but for values in it which are worked out when the datapack runs, as an
 * interpolated string holding them makes one: the parts showing its text in a message, in order, each plain text or
 * a part reading a value when the command sending the message runs, none with a style of its own. */
internal sealed record RunTimeTextValue(IReadOnlyList<TextComponentValue> Parts);
