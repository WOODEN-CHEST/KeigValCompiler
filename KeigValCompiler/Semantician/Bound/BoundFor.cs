using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Semantician.Bound;

/* "for", which runs its first part once, then its body for as long as its condition, converted to bool, is true,
 * testing it before each round and running its last part after each. With no condition, it goes on until it is
 * left. The locals its first part declares belong to the loop: its condition, its last part and its body see them,
 * and nothing after it does. */
internal sealed class BoundFor : BoundLoop
{
    // Internal fields.
    /* The locals the first part declares, in the order they are declared in. */
    internal IReadOnlyList<LocalSymbol> Locals { get; private init; }

    /* The first part, in order: the declaration of the loop's locals, or values standing as statements. */
    internal IReadOnlyList<BoundStatement> Initializers { get; private init; }
    internal BoundExpression? Condition { get; private init; }

    /* The last part, in order: values standing as statements. */
    internal IReadOnlyList<BoundStatement> Iterators { get; private init; }

    internal override IEnumerable<BoundNode> Children => Initializers
        .Concat<BoundNode>((Condition == null) ? Array.Empty<BoundNode>() : new BoundNode[] { Condition })
        .Append(Body)
        .Concat(Iterators);


    // Constructors.
    internal BoundFor(Statement syntax,
        IReadOnlyList<LocalSymbol> locals,
        IReadOnlyList<BoundStatement> initializers,
        BoundExpression? condition,
        IReadOnlyList<BoundStatement> iterators,
        BoundBlock body,
        LoopLabel label)
        : base(syntax, body, label)
    {
        Locals = locals ?? throw new ArgumentNullException(nameof(locals));
        Initializers = initializers ?? throw new ArgumentNullException(nameof(initializers));
        Condition = condition;
        Iterators = iterators ?? throw new ArgumentNullException(nameof(iterators));
    }
}
