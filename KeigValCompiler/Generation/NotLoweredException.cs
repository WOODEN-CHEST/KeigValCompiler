using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Generation;

/* Thrown where a part of a statement is one the compiler does not turn into commands, which gives up lowering the
 * statement: the loop over a body's statements catches it, reports its error at the line of the part it is about,
 * and goes on with the next statement. */
internal sealed class NotLoweredException : Exception
{
    // Internal fields.
    internal ErrorCreateOptions Error { get; private init; }

    /* What the error is about, whose line it is reported at, or null for a part the parser made without a line. */
    internal Statement? Syntax { get; private init; }


    // Constructors.
    internal NotLoweredException(ErrorCreateOptions error, Statement? syntax) : base(error.CreateMessage())
    {
        Error = error;
        Syntax = syntax;
    }
}
