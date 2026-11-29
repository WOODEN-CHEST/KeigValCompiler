using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* What a logarithm's program needs to know of its base b. The program sums a result's magnitude in three ints,
 * of units 10^k, 10^(k - 9) and 10^(k - 18), where UnitOffset is k: 0 for base ten, whose logarithms of a
 * decimal stay below 10^9, and 1 for e and two, whose reach 2.3 * 10^9 and 3.3 * 10^9 and are kept in tens.
 * Steps holds log_b(100 / R) for each step R in the second int's units, and StepResiduals what that rounds off,
 * in the third's. The slope, log_b(e) * 10^(9 - k), is SlopeHigh, its int part, and SlopeRest, a tenth of what
 * is left, as a float; SeriesScale is log_b(e) * 10^(18 - k), which takes the series' terms to the third int's
 * units. */
internal sealed record LogarithmBase(string Name, int UnitOffset, IntTable Steps, FloatTable StepResiduals,
    int SlopeHigh, float SlopeRest, float SeriesScale)
{
    // Internal fields.
    /* log_b(10) in the second int's units and the rest in the third's, which are the tables' first entries, at
     * R = 10, since 100 / 10 is 10. */
    internal int ScaleHigh => Steps.Entries[0];
    internal float ScaleRest => StepResiduals.Entries[0];
}
