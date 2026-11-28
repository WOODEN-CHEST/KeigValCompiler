namespace KeigValCompiler.Datapack.NumberProviders;

/* The names Java 26.3 gives its number providers, predicates and their fields, read from the game's code, and
 * the command an assignment becomes. As KGVL.cs does for KGVL's own syntax, this holds every one of them, so
 * that none is written where it is used. */
internal static class ProviderSyntax
{
    // Static fields.
    /* Keys. */
    internal const string KEY_TYPE = "type";
    internal const string KEY_INPUTS = "inputs";
    internal const string KEY_INPUT = "input";
    internal const string KEY_LEFT = "left";
    internal const string KEY_RIGHT = "right";
    internal const string KEY_BASE = "base";
    internal const string KEY_EXPONENT = "exponent";
    internal const string KEY_CONDITION = "condition";
    internal const string KEY_ON_TRUE = "on_true";
    internal const string KEY_ON_FALSE = "on_false";
    internal const string KEY_TARGET = "target";
    internal const string KEY_NAME = "name";
    internal const string KEY_SCORE = "score";
    internal const string KEY_VALUE = "value";
    /* int_value_check's bounds. The game's own name for them is "range", but its codec reads them from
     * "test". */
    internal const string KEY_TEST = "test";
    internal const string KEY_MIN = "min";
    internal const string KEY_MAX = "max";
    internal const string KEY_TERM = "term";
    internal const string KEY_TERMS = "terms";

    /* Provider types. Most are shared by int and float providers, which are told apart by where they stand. */
    internal const string TYPE_CONSTANT = "constant";
    internal const string TYPE_SCORE = "score";
    internal const string TYPE_FIXED = "fixed";
    internal const string TYPE_ADD = "add";
    internal const string TYPE_MUL = "mul";
    internal const string TYPE_AVG = "avg";
    internal const string TYPE_MIN = "min";
    internal const string TYPE_MAX = "max";
    internal const string TYPE_SUB = "sub";
    internal const string TYPE_DIV = "div";
    internal const string TYPE_MOD = "mod";
    internal const string TYPE_FLOOR_DIV = "floor_div";
    internal const string TYPE_FLOOR_MOD = "floor_mod";
    internal const string TYPE_POW = "pow";
    internal const string TYPE_NEGATE = "negate";
    internal const string TYPE_ABS = "abs";
    internal const string TYPE_FROM_FLOAT = "from_float";
    internal const string TYPE_FROM_INT = "from_int";
    internal const string TYPE_SQRT = "sqrt";
    internal const string TYPE_FLOOR = "floor";
    internal const string TYPE_TRUNCATE = "truncate";
    internal const string TYPE_CONDITIONAL = "conditional";

    /* Predicate types. */
    internal const string TYPE_INT_VALUE_CHECK = "int_value_check";
    internal const string TYPE_INVERTED = "inverted";
    internal const string TYPE_ALL_OF = "all_of";
    internal const string TYPE_ANY_OF = "any_of";

    /* Text. A float in SNBT carries a suffix, which JSON has no use for. */
    internal const char OBJECT_START = '{';
    internal const char OBJECT_END = '}';
    internal const char LIST_START = '[';
    internal const char LIST_END = ']';
    internal const char SEPARATOR = ',';
    internal const char KEY_VALUE_SEPARATOR = ':';
    internal const char QUOTE = '"';
    internal const char ESCAPE = '\\';
    internal const char DECIMAL_POINT = '.';
    internal const char FLOAT_SUFFIX = 'f';
    internal const string TRUE_TEXT = "true";
    internal const string FALSE_TEXT = "false";

    /* Files. A number provider file is data/<namespace>/<directory>/<path>.json for the identifier
     * <namespace>:<path>, the directory naming its registry, as the game's own data has them. */
    internal const string DATA_DIRECTORY = "data";
    internal const string INT_PROVIDER_DIRECTORY = "context_int_provider";
    internal const string FLOAT_PROVIDER_DIRECTORY = "context_float_provider";
    internal const string FILE_EXTENSION = ".json";
    internal const char NAMESPACE_SEPARATOR = ':';
    internal const char PATH_SEPARATOR = '/';

    /* Commands. An assignment is "execute store result score <holder> <objective> run compute default integer
     * <provider>". */
    internal const string ASSIGNMENT_COMMAND_START = "execute store result score";
    internal const string ASSIGNMENT_COMMAND_RUN = "run compute default integer";
    internal const char COMMAND_ARGUMENT_SEPARATOR = ' ';
}
