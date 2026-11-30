using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* What DecimalHyperbolic's core takes of a reduced magnitude: the tables' steps j; h and h1^2/2 as
 * DecimalTrigonometry.BuildRemainder gives them; the core's two terms, each as its int and its low digits, the
 * lower A = E - F' and the upper B = E + F'; and the exponent of the tables' scale, s, and n. */
internal sealed record HyperbolicParts(IntProvider TableSteps, IntProvider[] Remainder, IntProvider HalfSquare,
    IntProvider Lower, IntProvider LowerLow, IntProvider Upper, IntProvider UpperLow, IntProvider Scale,
    IntProvider Tens);
