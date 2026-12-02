namespace KeigValCompiler.Semantician.Bound;

/* What an operation written in a body does when its result does not fit its type, as C#'s checked and unchecked
 * contexts decide it. "checked" and "unchecked" decide it for the operations written inside them, the innermost
 * deciding, and not for the code of the functions called there; outside both, the project's checked_arithmetic
 * setting decides it for the user's code, and the standard library's code is unchecked.
 *
 * Every bound operator, compound assignment, "++", "--" and conversion records the context it is written in, but
 * the context changes what happens only for the predefined operations on integers and enums which can overflow:
 * unary "-", binary "+", "-", "*", "/" and "%", "++" and "--", the compound assignments made of them, with their
 * conversions back to a smaller type, and the explicit conversions from one integer, char or enum type to another,
 * lifted ones and those a user-defined conversion makes before its operator included. It never does for shifts,
 * bitwise operators, user-defined operators or decimals, whose operations never throw and whose conversions to
 * integers always do when the value does not fit. A constant is checked in every context but ExplicitlyUnchecked,
 * where it wraps around. */
internal enum OverflowContext
{
    /* Inside "checked", or outside both in a project which makes checked the default: a result which does not fit
     * throws OverflowException, as "MinValue / -1" and "MinValue % -1" of int and long do. */
    Checked,

    /* Inside "unchecked": a result which does not fit wraps around, keeping its low bits, as the code expects, as
     * hashes and random number generators do; "MinValue / -1" is MinValue and "MinValue % -1" is 0. */
    ExplicitlyUnchecked,

    /* Outside both, where checked is not the default: a result which does not fit wraps around, as inside
     * "unchecked", though the code is not expected to overflow often. */
    UncheckedByDefault
}
