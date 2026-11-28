namespace KeigValCompiler.Datapack.NumberProviders;

/* Thrown where the game's number provider throws an ArithmeticException: an int result outside int's range, a
 * division by zero, 0 to the power of 0, a negative power, or a float that is not finite or too large turned
 * into an int. In game it fails the command, and "execute store result" then stores 0; inside an
 * int_value_check it is swallowed and read as 0. Either way the result is silently wrong, so to the compiler it
 * means a broken program. */
internal class ProviderFailureException : Exception
{
    // Constructors.
    internal ProviderFailureException(string message) : base(message) { }
}
