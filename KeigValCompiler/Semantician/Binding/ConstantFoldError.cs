namespace KeigValCompiler.Semantician.Binding;

/* What makes working out a constant an error, as in C#, where constants are always checked. */
internal enum ConstantFoldError
{
    None,

    /* An integer result outside its type (C#'s CS0220). */
    Overflow,

    /* An integer divided by the constant zero, or its remainder by it (C#'s CS0020). */
    DivisionByZero
}
