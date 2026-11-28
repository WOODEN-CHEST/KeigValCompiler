namespace KeigValCompilerTest;

/* The two nine digit decimals either side of an exact value, which are one and the same where the exact value
 * is one of them or the result is a special value, and how far the exact value lies above Lower, in units of
 * Lower's last digit, from 0 up to 1. */
internal readonly record struct FaithfulRange((int Mantissa, int Exponent) Lower,
    (int Mantissa, int Exponent) Upper, double LowerDistance)
{
    // Internal methods.
    /* How far a result lies from the exact value, in units of the last digit, or null for a result which is
     * neither neighbour. */
    internal double? GetError((int Mantissa, int Exponent) result)
    {
        if (result == Lower)
        {
            return LowerDistance;
        }
        return (result == Upper) ? (1 - LowerDistance) : null;
    }
}
