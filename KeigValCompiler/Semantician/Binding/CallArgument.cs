using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Binding;

/* An argument written in a call, bound: its value, which for one written with "ref", "out" or "in" is the variable
 * passed, the name of the parameter it is given to when it names one, with where that name is written, and how it
 * is passed, as written. */
internal sealed record CallArgument(
    Statement Syntax,
    BoundExpression Value,
    string? Name,
    SourceFileOrigin? NameOrigin,
    FunctionParameterModifier Passing);
