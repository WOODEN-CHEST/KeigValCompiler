using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* A statement which could not be bound because of a mistake which has been reported, with whatever of it could be
 * bound below it. It counts as having errors, so that it is never treated as valid. */
internal sealed class BoundBadStatement : BoundStatement
{
    // Internal fields.
    internal IReadOnlyList<BoundNode> BoundParts { get; private init; }
    internal override IEnumerable<BoundNode> Children => BoundParts;


    // Protected fields.
    protected override bool IsErroneous => true;


    // Constructors.
    internal BoundBadStatement(Statement syntax, params BoundNode[] boundParts) : base(syntax)
    {
        BoundParts = boundParts ?? throw new ArgumentNullException(nameof(boundParts));
    }
}
