using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* An interpolated string converted to a TextComponent, which is made part by part rather than into a string first,
 * as C# makes an interpolated string handler: the parts it holds, in order, each run of text as a string literal and
 * each value substituted as it is bound, one without a type of its own converted to object, as in a string;
 * interpolated strings joined by "+" give the parts of each in turn. A value which is a component stays one, with
 * its own style, and any other is put in as its text. A TextComponent, and never a constant. */
internal sealed class BoundInterpolatedComponent : BoundExpression
{
    // Internal fields.
    /* What it is made from, as bound before it was converted: the interpolated string, or the interpolated strings
     * joined by "+", which are a string, and a constant when every value in them is a constant string other than
     * null. */
    internal BoundExpression Interpolated { get; private init; }

    internal IReadOnlyList<BoundExpression> Parts { get; private init; }

    internal override IEnumerable<BoundNode> Children => Parts;


    // Constructors.
    internal BoundInterpolatedComponent(Statement syntax, BoundExpression interpolated, SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Interpolated = interpolated ?? throw new ArgumentNullException(nameof(interpolated));
        List<BoundExpression> FoundParts = new();
        AddParts(interpolated, FoundParts);
        Parts = FoundParts;
    }


    // Private static methods.
    /* The parts of an interpolated string, or of interpolated strings joined by "+", each one's in turn. */
    private static void AddParts(BoundExpression interpolated, List<BoundExpression> parts)
    {
        switch (interpolated)
        {
            case BoundInterpolatedString Interpolation:
                parts.AddRange(Interpolation.Parts);
                break;

            case BoundBinaryOperator Joined:
                AddParts(Joined.Left, parts);
                AddParts(Joined.Right, parts);
                break;

            default:
                throw new ArgumentException($"\"{interpolated}\" is no interpolated string.", nameof(interpolated));
        }
    }
}
