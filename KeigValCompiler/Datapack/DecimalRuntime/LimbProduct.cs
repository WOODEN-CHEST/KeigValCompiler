using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The exact product of two magnitudes below 2^30, as DecimalBlocks.Product builds it: High is the product
 * divided by 10^9, Low the product modulo 10^9, and Guard the three digits below High, the product divided by
 * 10^6 modulo 1000, which are what rounding needs. */
internal sealed record LimbProduct(IntProvider High, IntProvider Low, IntProvider Guard);
