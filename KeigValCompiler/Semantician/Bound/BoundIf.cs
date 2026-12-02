using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* "if", which runs its body when its condition, converted to bool, is true, and its "else" body, if it has one,
 * when it is false. "else if" is an "else" body holding the next "if" alone. */
internal sealed class BoundIf : BoundStatement
{
    // Internal fields.
    internal BoundExpression Condition { get; private init; }
    internal BoundBlock Body { get; private init; }
    internal BoundBlock? ElseBody { get; private init; }
    internal override IEnumerable<BoundNode> Children =>
        (ElseBody == null) ? new BoundNode[] { Condition, Body } : new BoundNode[] { Condition, Body, ElseBody };


    // Constructors.
    internal BoundIf(Statement syntax, BoundExpression condition, BoundBlock body, BoundBlock? elseBody)
        : base(syntax)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        Body = body ?? throw new ArgumentNullException(nameof(body));
        ElseBody = elseBody;
    }
}
