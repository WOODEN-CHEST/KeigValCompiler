namespace KeigValCompiler.Semantician.Library;

/* A member the standard library writes in KGVL rather than declaring builtin, which the compiler knows all the same,
 * because a rule of the language names it. String's operators are among C#'s predefined operators, so they are found
 * as those are, not as operators string declares, and strings concatenated or compared are a constant when both
 * strings are, as in C#, though what runs when they are not is the library's own code. Each is found by its
 * signature, as a builtin member is (LibraryBindingTable). */
internal enum WellKnownMember
{
    /* string + string. */
    StringConcatenation,

    /* string + object, and object + string, which are never constants. */
    StringObjectConcatenation,
    ObjectStringConcatenation,

    /* string != string. */
    StringInequality
}
