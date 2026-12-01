using KeigValCompiler.Datapack.Text;

namespace KeigValCompiler.Generation;

/* A text component builder known when compiling, as the component it holds so far. */
internal sealed record TextBuilderValue(TextComponentValue Component);
