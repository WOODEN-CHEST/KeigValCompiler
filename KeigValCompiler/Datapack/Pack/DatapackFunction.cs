using KeigValCompiler.Datapack.Commands;

namespace KeigValCompiler.Datapack.Pack;

/* A function of the datapack: the commands of one .mcfunction file, in the order they run. It has no name of its
 * own until the datapack is written, when a name provider gives it one, so that functions can be made, merged and
 * dropped freely before then. An admin function is the exception: operators type its plain name, in the admin
 * module, as spec/runtime.md describes. A macro function may hold macro lines, and every call gives it the
 * compound they read their arguments from; a plain function holds none. Where a function came from is kept, for
 * what reads the model, such as the tests. */
internal sealed class DatapackFunction
{
    // Static fields.
    /* What an admin function's plain name may hold besides lowercase ASCII letters and digits: what every path of
     * an identifier may, and no '/', so that its file is in the admin module's own directory. */
    private const string ADMIN_NAME_PUNCTUATION = "_-";


    // Internal fields.
    internal List<DatapackCommand> Commands { get; } = new();

    /* What the function was made from, as messages and the tests name it, such as a KGVL function's name. */
    internal string Origin { get; private init; }

    /* Whether the function is a macro function, which every call gives arguments. */
    internal bool IsMacro { get; private init; }

    /* The plain name of an admin function, such as "resume", or null for any other function, whose name is
     * generated. */
    internal string? AdminName { get; private init; }


    // Constructors.
    /* A plain function. */
    internal DatapackFunction(string origin) : this(origin, false, null) { }

    internal DatapackFunction(string origin, bool isMacro) : this(origin, isMacro, null) { }

    private DatapackFunction(string origin, bool isMacro, string? adminName)
    {
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        IsMacro = isMacro;
        AdminName = adminName;
    }


    // Internal static methods.
    /* A plain admin function, which operators run by its name. */
    internal static DatapackFunction CreateAdmin(string name, string origin)
    {
        ArgumentNullException.ThrowIfNull(name, nameof(name));
        if ((name.Length == 0) || !name.All(character => char.IsAsciiDigit(character)
            || char.IsAsciiLetterLower(character) || ADMIN_NAME_PUNCTUATION.Contains(character)))
        {
            throw new ArgumentException($"\"{name}\" holds what an admin function's name may not, which is only "
                + $"lowercase letters, digits and \"{ADMIN_NAME_PUNCTUATION}\".", nameof(name));
        }
        return new(origin, false, name);
    }
}
