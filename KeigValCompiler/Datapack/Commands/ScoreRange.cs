using System.Globalization;

namespace KeigValCompiler.Datapack.Commands;

/* A range of scores, as "execute if score ... matches" reads it: the scores from a lowest to a highest one, both
 * included, either of which may be left out, though not both, written "..1", "0..9" or "2147483643..", or "5" for
 * one score. A range is made only by the methods below; one left as its default has no bound, and no form the
 * game reads. */
internal readonly struct ScoreRange
{
    // Internal fields.
    /* The lowest score in the range, or null for none. */
    internal int? Min { get; private init; }

    /* The highest score in the range, or null for none. */
    internal int? Max { get; private init; }


    // Constructors.
    private ScoreRange(int? min, int? max)
    {
        Min = min;
        Max = max;
    }


    // Internal static methods.
    internal static ScoreRange Exactly(int score) => new(score, score);

    internal static ScoreRange AtLeast(int min) => new(min, null);

    internal static ScoreRange AtMost(int max) => new(null, max);

    /* The scores from min to max, which the game refuses when min is above max. */
    internal static ScoreRange Between(int min, int max)
    {
        if (min > max)
        {
            throw new ArgumentException($"The range from {min} to {max} is empty, which the game refuses.",
                nameof(max));
        }
        return new(min, max);
    }


    // Internal methods.
    internal string Write()
    {
        if ((Min == null) && (Max == null))
        {
            throw new InvalidOperationException("A range with no bound has no form the game reads.");
        }
        if (Min == Max)
        {
            return Min!.Value.ToString(CultureInfo.InvariantCulture);
        }
        return Min?.ToString(CultureInfo.InvariantCulture) + CommandSyntax.RANGE_SEPARATOR
            + Max?.ToString(CultureInfo.InvariantCulture);
    }


    // Inherited methods.
    public override string ToString() => ((Min == null) && (Max == null)) ? string.Empty : Write();
}
