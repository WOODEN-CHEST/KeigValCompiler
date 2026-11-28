namespace KeigValCompiler.Datapack.DecimalRuntime;

/* How a decimal is rounded to a whole number of some unit: Truncate, Floor, Ceiling and Round. */
internal enum DecimalRoundingMode
{
    TowardsZero,
    Down,
    Up,
    HalfAwayFromZero
}
