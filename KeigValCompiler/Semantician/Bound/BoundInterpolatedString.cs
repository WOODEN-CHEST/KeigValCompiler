using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* An interpolated string, $"a{b}c": the parts it joins, in order, each run of text as a string literal and each value
 * substituted as it is bound, one without a type of its own, as null and "default" written alone, converted to
 * object. The code turns each part into text as C# does: a string as it is, null as nothing, and anything else as its
 * ToString gives it, which Object declares builtin. A string, and a constant when every value substituted is a
 * constant string other than null, as in C# since version 10. Converted to a TextComponent, it is made a
 * BoundInterpolatedComponent of its parts instead. */
internal sealed class BoundInterpolatedString : BoundExpression
{
    // Internal fields.
    internal IReadOnlyList<BoundExpression> Parts { get; private init; }

    internal override IEnumerable<BoundNode> Children => Parts;


    // Constructors.
    internal BoundInterpolatedString(Statement syntax,
        IReadOnlyList<BoundExpression> parts,
        SemanticType type,
        ConstantValue? constantValue)
        : base(syntax, type, constantValue)
    {
        Parts = parts ?? throw new ArgumentNullException(nameof(parts));
    }
}
