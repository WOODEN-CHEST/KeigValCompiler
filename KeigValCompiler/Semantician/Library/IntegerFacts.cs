namespace KeigValCompiler.Semantician.Library;

/* What one of the eight integer types is: its sign and width, and so the range of values it holds. The
 * library's bindings and the constants in function bodies both read them from here. */
internal sealed record IntegerFacts(LibraryType Type, bool IsSigned, int BitCount)
{
    // Static fields.
    internal static IReadOnlyList<IntegerFacts> All { get; } = new IntegerFacts[]
    {
        new(LibraryTypes.Int8, true, 8),
        new(LibraryTypes.UInt8, false, 8),
        new(LibraryTypes.Int16, true, 16),
        new(LibraryTypes.UInt16, false, 16),
        new(LibraryTypes.Int32, true, 32),
        new(LibraryTypes.UInt32, false, 32),
        new(LibraryTypes.Int64, true, 64),
        new(LibraryTypes.UInt64, false, 64)
    };


    // Internal fields.
    internal Int128 Minimum => IsSigned ? -(Int128.One << (BitCount - 1)) : Int128.Zero;
    internal Int128 Maximum => (Int128.One << (IsSigned ? (BitCount - 1) : BitCount)) - 1;


    // Internal static methods.
    /* The facts of an integer type, or null for any other type. */
    internal static IntegerFacts? Of(LibraryType type)
    {
        ArgumentNullException.ThrowIfNull(type, nameof(type));

        return All.FirstOrDefault(facts => facts.Type == type);
    }
}
