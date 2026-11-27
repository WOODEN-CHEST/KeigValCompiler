namespace KeigValCompiler.Semantician.Bound;

/* Where the operator a bound operator runs comes from. */
internal enum OperatorSource
{
    /* Declared by a type as an operator overload: a user-defined one, or one of the standard library's builtin
     * operators on its built-in types, which stand in for C#'s predefined ones, and which the backend implements
     * by their intrinsic operations. */
    Declared,

    /* Whether two references are to the same object, which C# gives every reference type. */
    ReferenceEquality,

    /* Whether a Nullable compared with null has no value, which C# allows for every Nullable, whatever its value
     * type declares. */
    NullableEquality,

    /* The operators C# gives every enum, which work on the enum's values, ints. */
    Enumeration,

    /* Combining, removing and comparing delegates, which C# gives every delegate type. */
    Delegate,

    /* "&&" and "||" on bool, which run their right operand only when the left one does not decide the answer. */
    Logical
}
