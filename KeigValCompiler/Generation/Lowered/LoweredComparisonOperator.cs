namespace KeigValCompiler.Generation.Lowered;

/* How a comparison of two registers compares the left one's value with the right one's. */
internal enum LoweredComparisonOperator
{
    Less,
    LessOrEqual,
    Equal,
    GreaterOrEqual,
    Greater
}
