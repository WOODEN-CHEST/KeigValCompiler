using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* "throw exception" used as a value, where C# allows it: a branch of "?:", the right side of "??", or a "=>" body.
 * It gives no value, so it has no type, and it converts to any type the place it stands in needs. The exception is
 * converted to the library's Exception. */
internal sealed class BoundThrowExpression : BoundExpression
{
    // Internal fields.
    internal BoundExpression Thrown { get; private init; }

    internal override IEnumerable<BoundNode> Children => new BoundNode[] { Thrown };


    // Constructors.
    internal BoundThrowExpression(Statement syntax, BoundExpression thrown)
        : base(syntax, null, null)
    {
        Thrown = thrown ?? throw new ArgumentNullException(nameof(thrown));
    }
}
