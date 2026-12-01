using System.Text;

namespace KeigValCompiler.Datapack.Naming;

/* The name providers of one datapack, as spec/naming.md describes them, each with a counter of its own: scoreboard
 * objectives and entity tags, written "kgvl.<namespace>_<counter in base 62>", and functions, definable items of
 * the main module, written "<namespace>_main:<counter in base 36>". The project's namespace is part of every
 * name, so that two packs never share one. */
internal sealed class DatapackNames
{
    // Static fields.
    private const string BASE_36_DIGITS = "0123456789abcdefghijklmnopqrstuvwxyz";
    private const string BASE_62_DIGITS = BASE_36_DIGITS + "ABCDEFGHIJKLMNOPQRSTUVWXYZ";


    // Internal fields.
    /* The namespace of the main module, "<namespace>_main", which holds the datapack's own definable items. */
    internal string MainModule { get; private init; }

    internal NameProvider Objectives { get; private init; }
    internal NameProvider EntityTags { get; private init; }
    internal NameProvider Functions { get; private init; }


    // Constructors.
    internal DatapackNames(string projectNameSpace)
    {
        ArgumentNullException.ThrowIfNull(projectNameSpace, nameof(projectNameSpace));

        MainModule = projectNameSpace + DatapackSyntax.MAIN_MODULE_SUFFIX;
        string ScoreboardPrefix = DatapackSyntax.OBJECTIVE_PREFIX + projectNameSpace + DatapackSyntax.NAME_SEPARATOR;
        Objectives = new(counter => ScoreboardPrefix + Write(counter, BASE_62_DIGITS));
        EntityTags = new(counter => ScoreboardPrefix + Write(counter, BASE_62_DIGITS));
        Functions = new(counter => MainModule + DatapackSyntax.IDENTIFIER_SEPARATOR + Write(counter, BASE_36_DIGITS));
    }


    // Internal static methods.
    /* A counter's value in the base the digits give, its most significant digit first, so 62 is "10" in base
     * 62. */
    internal static string Write(long value, string digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(value));
        ArgumentNullException.ThrowIfNull(digits, nameof(digits));

        StringBuilder Builder = new();
        long Remaining = value;
        do
        {
            Builder.Insert(0, digits[(int)(Remaining % digits.Length)]);
            Remaining /= digits.Length;
        } while (Remaining > 0);
        return Builder.ToString();
    }
}
