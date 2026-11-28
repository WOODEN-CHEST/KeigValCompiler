using KeigValCompiler.Semantician;

namespace KeigValCompilerTest;

/* Random decimals from a fixed seed, so that a failure repeats, weighted towards the cases that break
 * arithmetic: mantissas at the ends of their range and at halves, exponents near zero, at the ends of the
 * usable range and anywhere between, and now and then a special value. These are the research prototype's
 * generators. */
internal sealed class DecimalGenerator
{
    // Static fields.
    private static readonly int[] EDGE_MANTISSAS = { 100_000_000, 100_000_001, 500_000_000, 499_999_999,
        999_999_999, 999_999_998, 314_159_265, 199_999_999, 200_000_000 };
    private static readonly int[] EDGE_EXPONENTS = { TwoIntDecimal.MAX_EXPONENT, TwoIntDecimal.MAX_EXPONENT - 1,
        TwoIntDecimal.MIN_EXPONENT, TwoIntDecimal.MIN_EXPONENT + 1, 0, 1, -1, 8, 9, 7, -2 };
    private static readonly TwoIntDecimal[] SPECIALS = { TwoIntDecimal.NaN, TwoIntDecimal.PositiveInfinity,
        TwoIntDecimal.NegativeInfinity, TwoIntDecimal.Zero };

    /* One draw in this many is an edge mantissa, and one in this many decimals a special value. */
    private const int EDGE_MANTISSA_ODDS = 10;
    private const int SPECIAL_ODDS = 30;
    private const int NEAR_EXPONENT_LIMIT = 20;


    // Internal fields.
    internal Random Random { get; private init; }


    // Constructors.
    internal DecimalGenerator(int seed)
    {
        Random = new(seed);
    }


    // Internal methods.
    internal int NextMantissa()
    {
        int Magnitude = (Random.Next(EDGE_MANTISSA_ODDS) == 0)
            ? EDGE_MANTISSAS[Random.Next(EDGE_MANTISSAS.Length)]
            : Random.Next(TwoIntDecimal.MIN_MANTISSA, TwoIntDecimal.MAX_MANTISSA + 1);
        return (Random.Next(2) == 0) ? Magnitude : -Magnitude;
    }

    /* Mostly near zero, where values meet each other, a fifth anywhere, and the rest at the edges. */
    internal int NextExponent()
    {
        int Choice = Random.Next(100);
        if (Choice < 70)
        {
            return Random.Next(-NEAR_EXPONENT_LIMIT, NEAR_EXPONENT_LIMIT + 1);
        }
        if (Choice < 90)
        {
            return Random.Next(TwoIntDecimal.MIN_EXPONENT, TwoIntDecimal.MAX_EXPONENT + 1);
        }
        return EDGE_EXPONENTS[Random.Next(EDGE_EXPONENTS.Length)];
    }

    internal TwoIntDecimal NextDecimal(bool isSpecialAllowed = true)
    {
        if (isSpecialAllowed && (Random.Next(SPECIAL_ODDS) == 0))
        {
            return SPECIALS[Random.Next(SPECIALS.Length)];
        }
        return TwoIntDecimal.FromComponents(NextMantissa(), NextExponent());
    }

    /* A value whose exponent is within maxShift of the one given, or any value if that one is not a finite
     * number other than zero. */
    internal TwoIntDecimal NextNear(TwoIntDecimal value, int maxShift)
    {
        if (!TwoIntDecimal.IsFinite(value) || TwoIntDecimal.IsZero(value))
        {
            return NextDecimal();
        }
        int Exponent = (int)Math.Clamp((long)value.Exponent + Random.Next(-maxShift, maxShift + 1),
            TwoIntDecimal.MIN_EXPONENT, TwoIntDecimal.MAX_EXPONENT);
        return TwoIntDecimal.FromComponents(NextMantissa(), Exponent);
    }

    internal int Next(int minValue, int maxValue) => Random.Next(minValue, maxValue);
}
