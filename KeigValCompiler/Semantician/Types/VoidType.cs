namespace KeigValCompiler.Semantician.Types;

/* The type of a call to a function which returns nothing. It is no value: it converts to no type and has no
 * members, so a call of it can stand only as a statement of its own, and using it as a value is reported where
 * it is used, as C# reports it, by whatever cannot take it. There is only the one, which is equal only to
 * itself. */
internal sealed class VoidType : SemanticType
{
    // Static fields.
    internal static VoidType Instance { get; } = new();


    // Internal fields.
    internal override bool IsValueType => false;


    // Constructors.
    private VoidType() : base(false) { }


    // Internal methods.
    internal override SemanticType Substitute(TypeSubstitution substitution)
    {
        return this;
    }

    internal override SemanticType WithNullableAnnotation(bool isNullableAnnotated)
    {
        return this;
    }


    // Inherited methods.
    public override bool Equals(SemanticType? other)
    {
        return ReferenceEquals(this, other);
    }

    public override int GetHashCode()
    {
        return 1;
    }

    public override string ToString()
    {
        return KGVL.KEYWORD_VOID;
    }
}
