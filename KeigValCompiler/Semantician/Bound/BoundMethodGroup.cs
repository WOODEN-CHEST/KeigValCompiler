using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* The functions a name found, before a call chooses among them: the group of every function of the name the
 * lookup found, each with the type holding it as seen where it is named, null for one a namespace holds, with
 * what an instance function of it would run on, and whether a static one can be reached from where it is named.
 * It is no value, and has no type; only a call takes it.
 *
 * An instance function runs on the value before the '.', or, for a name on its own, on the object the code runs
 * on; there is none when a type stands before the '.', or the code is static, or the name was found in a type
 * around the innermost one. A static function, or one a namespace holds, is reached through a type, a namespace,
 * or a name on its own, but not through a value. A name which is both a value and its own type, as C#'s "Color
 * Color" rule has it, reaches both kinds, and the value's messages are held until the call chooses its meaning. */
internal sealed class BoundMethodGroup : BoundExpression
{
    // Internal fields.
    /* The name, with the type arguments written for the functions. */
    internal IdentifiableAccessStatement Name { get; private init; }
    internal IReadOnlyList<(PackFunction Function, DeclaredType? ContainingType)> Functions { get; private init; }

    /* What an instance function would run on, or null when none can be reached from here. */
    internal BoundExpression? InstanceReceiver { get; private init; }
    internal bool IsStaticReachable { get; private init; }

    /* Whether the name is in a starting value, which is worked out before the object it belongs to is made, which
     * is why no instance function can be reached there. */
    internal bool IsInInitializer { get; private init; }

    /* Whether the name was reached through a type written before the '.', which reaches no instance function. */
    internal bool IsThroughType { get; init; }

    /* For a name which is both a value and its own type: the messages binding the value gave, reported only if
     * the call chooses an instance function. */
    internal CompilerMessageCollection? ValueMessages { get; private init; }

    internal override IEnumerable<BoundNode> Children =>
        (InstanceReceiver == null) ? Array.Empty<BoundNode>() : new BoundNode[] { InstanceReceiver };


    // Constructors.
    internal BoundMethodGroup(IdentifiableAccessStatement name,
        IReadOnlyList<(PackFunction Function, DeclaredType? ContainingType)> functions,
        BoundExpression? instanceReceiver,
        bool isStaticReachable,
        bool isInInitializer,
        CompilerMessageCollection? valueMessages)
        : base(name, null, null)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Functions = functions ?? throw new ArgumentNullException(nameof(functions));
        InstanceReceiver = instanceReceiver;
        IsStaticReachable = isStaticReachable;
        IsInInitializer = isInInitializer;
        ValueMessages = valueMessages;
    }
}
