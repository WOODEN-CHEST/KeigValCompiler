namespace KeigValCompiler.Semantician.Library;

/* Every member signature the compiler implements itself, and the operation each one is. It is filled
 * by the binding providers, then matched against the library's builtin members once their signatures
 * are resolved. The match runs both ways: a builtin member with no signature here has nothing to
 * implement it, and a signature no member matched implements something the library does not
 * declare. Either means the library and the compiler have drifted apart.
 *
 * It also holds the signatures of the members the library writes in KGVL which the compiler relies on
 * (WellKnownMember), matched against the library's other members the same way, one way: a member with
 * none of these signatures is simply the library's own, but a signature nothing matched is missing. */
internal class LibraryBindingTable
{
    // Internal fields.
    internal int Count => _operations.Count;
    internal IEnumerable<MemberSignature> Signatures => _operations.Keys;
    internal IEnumerable<MemberSignature> UnmatchedSignatures =>
        _operations.Keys.Where(signature => !_matchedSignatures.Contains(signature));
    internal IEnumerable<MemberSignature> UnmatchedWellKnownSignatures =>
        _wellKnownMembers.Keys.Where(signature => !_matchedSignatures.Contains(signature));


    // Private fields.
    private readonly Dictionary<MemberSignature, IntrinsicOperation> _operations = new();
    private readonly Dictionary<MemberSignature, WellKnownMember> _wellKnownMembers = new();
    private readonly HashSet<MemberSignature> _matchedSignatures = new();


    // Internal methods.
    /* Binding one signature twice is a mistake in the compiler rather than in the library, so it
     * throws instead of being reported. */
    internal void AddIntrinsic(MemberSignature signature, IntrinsicOperation operation)
    {
        ArgumentNullException.ThrowIfNull(signature, nameof(signature));

        if (_wellKnownMembers.TryGetValue(signature, out WellKnownMember Known))
        {
            throw new ArgumentException($"The signature \"{signature}\" is bound twice, to the well-known "
                + $"{Known} and to {operation}.", nameof(signature));
        }
        if (!_operations.TryAdd(signature, operation))
        {
            throw new ArgumentException($"The signature \"{signature}\" is bound twice, to "
                + $"{_operations[signature]} and to {operation}.", nameof(signature));
        }
    }

    /* A signature the library writes in KGVL, which the compiler relies on finding. Binding it twice, or
     * also to an operation, throws, as for an intrinsic. */
    internal void AddWellKnown(MemberSignature signature, WellKnownMember member)
    {
        ArgumentNullException.ThrowIfNull(signature, nameof(signature));

        if (_operations.TryGetValue(signature, out IntrinsicOperation Operation))
        {
            throw new ArgumentException($"The signature \"{signature}\" is bound twice, to {Operation} and to "
                + $"the well-known {member}.", nameof(signature));
        }
        if (!_wellKnownMembers.TryAdd(signature, member))
        {
            throw new ArgumentException($"The signature \"{signature}\" is bound twice, to the well-known "
                + $"{_wellKnownMembers[signature]} and to {member}.", nameof(signature));
        }
    }

    /* The operation a builtin member's signature is bound to, or null if none is. A signature found
     * here counts as matched from then on. */
    internal IntrinsicOperation? MatchIntrinsic(MemberSignature signature)
    {
        ArgumentNullException.ThrowIfNull(signature, nameof(signature));

        if (!_operations.TryGetValue(signature, out IntrinsicOperation Operation))
        {
            return null;
        }
        _matchedSignatures.Add(signature);
        return Operation;
    }

    /* The well-known member a member the library writes in KGVL is, or null if its signature is none of
     * them. A signature found here counts as matched from then on. */
    internal WellKnownMember? MatchWellKnown(MemberSignature signature)
    {
        ArgumentNullException.ThrowIfNull(signature, nameof(signature));

        if (!_wellKnownMembers.TryGetValue(signature, out WellKnownMember Member))
        {
            return null;
        }
        _matchedSignatures.Add(signature);
        return Member;
    }
}
