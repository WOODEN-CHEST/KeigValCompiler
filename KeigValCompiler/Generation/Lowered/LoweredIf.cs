using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Generation.Lowered;

/* "if": tests a condition, then runs its then block when the condition holds and its else block, which may be
 * empty, when it does not. The statements working the condition out come before it, so that it reads only the
 * registers its condition tests. An "else if" is an else block holding the statements working out the next
 * condition and the next "if". */
internal sealed class LoweredIf : LoweredStatement
{
    // Internal fields.
    internal LoweredCondition Condition { get; private init; }
    internal LoweredBlock Then { get; private init; }
    internal LoweredBlock Else { get; private init; }
    internal override IEnumerable<Register> Reads => Condition.Reads;
    internal override IEnumerable<Register> Writes => Array.Empty<Register>();
    internal override IEnumerable<LoweredBlock> Blocks => new[] { Then, Else };


    // Constructors.
    internal LoweredIf(LoweredCondition condition, LoweredBlock then, LoweredBlock otherwise)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        Then = then ?? throw new ArgumentNullException(nameof(then));
        Else = otherwise ?? throw new ArgumentNullException(nameof(otherwise));
    }
}
