using System.Text;

namespace KeigValCompiler.Datapack.Naming;

/* The name providers of one datapack, as spec/naming.md describes them, each with a counter of its own: scoreboard
 * objectives and entity tags, written "kgvl.<namespace>_<counter in base 62>", functions, definable items of
 * the main module, written "<namespace>_main:<counter in base 36>", and keys of the main storage, which are also
 * the names of macro arguments, written as their counter in base 62. The project's namespace is part of every
 * name, so that two packs never share one, but for storage keys, which only the pack's own storage holds. */
internal sealed class DatapackNames
{
    // Internal fields.
    /* The namespace of the main module, "<namespace>_main", which holds the datapack's own definable items. */
    internal string MainModule { get; private init; }

    /* The identifier of the storage the datapack keeps its data in, "<namespace>:main". */
    internal string MainStorage { get; private init; }

    internal NameProvider Objectives { get; private init; }
    internal NameProvider EntityTags { get; private init; }
    internal NameProvider Functions { get; private init; }
    internal NameProvider StorageKeys { get; private init; }


    // Constructors.
    internal DatapackNames(string projectNameSpace)
    {
        ArgumentNullException.ThrowIfNull(projectNameSpace, nameof(projectNameSpace));

        MainModule = projectNameSpace + DatapackSyntax.MAIN_MODULE_SUFFIX;
        MainStorage = projectNameSpace + DatapackSyntax.IDENTIFIER_SEPARATOR + DatapackSyntax.MAIN_STORAGE_PATH;
        string ScoreboardPrefix = DatapackSyntax.OBJECTIVE_PREFIX + projectNameSpace + DatapackSyntax.NAME_SEPARATOR;
        Objectives = new(counter => ScoreboardPrefix + Write(counter, DatapackSyntax.BASE_62_DIGITS));
        EntityTags = new(counter => ScoreboardPrefix + Write(counter, DatapackSyntax.BASE_62_DIGITS));
        Functions = new(counter => MainModule + DatapackSyntax.IDENTIFIER_SEPARATOR
            + Write(counter, DatapackSyntax.BASE_36_DIGITS));
        StorageKeys = new(counter => Write(counter, DatapackSyntax.BASE_62_DIGITS));
    }


    // Internal static methods.
    /* The identifier of an admin function, "<namespace>_admin:<its name>": the admin module holds the admin
     * functions under their plain names, which operators type, and which the runtime's messages name them by. */
    internal static string GetAdminFunction(string projectNameSpace, string name)
    {
        ArgumentNullException.ThrowIfNull(projectNameSpace, nameof(projectNameSpace));
        ArgumentNullException.ThrowIfNull(name, nameof(name));
        return projectNameSpace + DatapackSyntax.ADMIN_MODULE_SUFFIX + DatapackSyntax.IDENTIFIER_SEPARATOR + name;
    }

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
