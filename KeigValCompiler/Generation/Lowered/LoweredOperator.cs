namespace KeigValCompiler.Generation.Lowered;

/* The operations between two registers, each giving the target what it held worked out with the source's value,
 * wrapping around as 32-bit ints do: the sum, the difference, and the product. */
internal enum LoweredOperator
{
    Add,
    Subtract,
    Multiply
}
