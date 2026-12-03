namespace KeigValCompiler.Datapack;

/* The names of a datapack's files and directories, the keys of its JSON files, and the pieces its generated names
 * are made of, as Java 26.3 reads them and spec/runtime.md and spec/naming.md describe them. As KGVL.cs does for
 * KGVL's own syntax, this holds every one of them, so that none is written where it is used. */
internal static class DatapackSyntax
{
    // Static fields.
    /* The data format the compiler targets, Java 26.3's, as both the oldest and the newest a pack works with. */
    internal const int PACK_FORMAT = 121;

    /* Files and directories. */
    internal const string PACK_META_FILE = "pack.mcmeta";
    internal const string BUILD_FILE = "kgvl-build.json";
    internal const string DATA_DIRECTORY = "data";
    internal const string TAGS_DIRECTORY = "tags";
    internal const string FUNCTION_DIRECTORY = "function";
    internal const string FUNCTION_EXTENSION = ".mcfunction";
    internal const string JSON_EXTENSION = ".json";
    internal const string MINECRAFT_NAMESPACE = "minecraft";
    internal const string LOAD_TAG = "load";
    internal const string TICK_TAG = "tick";

    /* What ends each command of a function's file. */
    internal const char LINE_SEPARATOR = '\n';

    /* Keys of the JSON files. */
    internal const string KEY_PACK = "pack";
    internal const string KEY_DESCRIPTION = "description";
    internal const string KEY_MIN_FORMAT = "min_format";
    internal const string KEY_MAX_FORMAT = "max_format";
    internal const string KEY_VALUES = "values";
    internal const string KEY_COMPILER_VERSION = "compiler_version";

    /* Generated names. */
    internal const string OBJECTIVE_PREFIX = "kgvl.";
    internal const string MAIN_MODULE_SUFFIX = "_main";
    internal const char NAME_SEPARATOR = '_';
    internal const char IDENTIFIER_SEPARATOR = ':';
    internal const char PATH_SEPARATOR = '/';

    /* Names which are not generated: the module of the admin functions, "<namespace>_admin", the path of the
     * main storage's identifier, "<namespace>:main", the fake player holding every score of the datapack, the
     * main storage's list of frames, the stack, and its compound of the texts messages read. */
    internal const string ADMIN_MODULE_SUFFIX = "_admin";
    internal const string MAIN_STORAGE_PATH = "main";
    internal const string SCORE_HOLDER = "#kgvl";
    internal const string STACK_KEY = "Stack";
    internal const string MESSAGE_TEXT_KEY = "MessageText";

    /* The digits counters are written with in generated names, most significant first: base 36 for the main
     * module's items, whose identifiers are lowercase, and base 62 for scoreboard objectives and entity tags. */
    internal const string BASE_36_DIGITS = "0123456789abcdefghijklmnopqrstuvwxyz";
    internal const string BASE_62_DIGITS = BASE_36_DIGITS + "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
}
