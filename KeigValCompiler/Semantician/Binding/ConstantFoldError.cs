namespace KeigValCompiler.Semantician.Binding;

/* What makes working out a constant an error, as in C#, where constants are checked unless written inside
 * "unchecked". */
internal enum ConstantFoldError
{
    None,

    /* An integer result outside its type, or a remainder whose quotient would be, outside "unchecked" (C#'s
     * CS0220). */
    Overflow,

    /* An integer divided by the constant zero, or its remainder by it, in every context (C#'s CS0020). */
    DivisionByZero
}
