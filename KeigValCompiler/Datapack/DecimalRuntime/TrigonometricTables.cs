using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The tables a sine, cosine or tangent is worked out from: sin and cos at every whole number of steps from 0 to
 * the last step a reduced angle of at most pi/4 rounds to, each to eighteen digits as two ints, the nearest in
 * units of 10^-9 and what that rounds off, in units of 10^-18, all read at the one index. Step is the step in
 * units of 10^-9, a decimal, so that an angle less a whole number of steps stays exact. */
internal sealed record TrigonometricTables(int Step, IntTable Sines, IntTable SineLows, IntTable Cosines,
    IntTable CosineLows);
