namespace KeigValCompiler.Datapack.Commands;

/* The words of the commands the compiler writes, as Java 26.3's command grammar reads them. As KGVL.cs does for
 * KGVL's own syntax, this holds every one of them, so that none is written where it is used. */
internal static class CommandSyntax
{
    // Static fields.
    internal const string TELLRAW = "tellraw";
    internal const string TITLE = "title";
    internal const string TITLE_ACTION_BAR = "actionbar";

    /* Every player online, and the one running the command, such as the operator running an admin function. */
    internal const string SELECTOR_ALL_PLAYERS = "@a";
    internal const string SELECTOR_SELF = "@s";

    internal const char ARGUMENT_SEPARATOR = ' ';

    /* Commands and the words of their forms, each shared by every command which has it. */
    internal const string SCOREBOARD = "scoreboard";
    internal const string OBJECTIVES = "objectives";
    internal const string PLAYERS = "players";
    internal const string EXECUTE = "execute";
    internal const string RETURN = "return";
    internal const string FUNCTION = "function";
    internal const string DATA = "data";
    internal const string GAMERULE = "gamerule";
    internal const string SAY = "say";
    internal const string SCHEDULE = "schedule";
    internal const string ADD = "add";
    internal const string REMOVE = "remove";
    internal const string SET = "set";
    internal const string GET = "get";
    internal const string APPEND = "append";
    internal const string STORAGE = "storage";
    internal const string SCORE = "score";

    /* scoreboard. A register's objective only changes by commands. */
    internal const string CRITERION_DUMMY = "dummy";
    internal const string OPERATION = "operation";
    internal const string RESET = "reset";

    /* scoreboard players operation's operators. */
    internal const string OPERATOR_ASSIGN = "=";
    internal const string OPERATOR_ADD = "+=";
    internal const string OPERATOR_SUBTRACT = "-=";
    internal const string OPERATOR_MULTIPLY = "*=";
    internal const string OPERATOR_FLOOR_DIVIDE = "/=";
    internal const string OPERATOR_FLOOR_MODULO = "%=";
    internal const string OPERATOR_MIN = "<";
    internal const string OPERATOR_MAX = ">";
    internal const string OPERATOR_SWAP = "><";

    /* execute. */
    internal const string IF = "if";
    internal const string UNLESS = "unless";
    internal const string MATCHES = "matches";
    internal const string STORE = "store";
    internal const string RESULT = "result";
    internal const string SUCCESS = "success";
    internal const string RUN = "run";
    /* The type of the NBT tag "execute store ... storage" writes. */
    internal const string TAG_TYPE_INT = "int";

    /* The comparisons of "execute if score" between two scores. */
    internal const string COMPARISON_LESS = "<";
    internal const string COMPARISON_LESS_OR_EQUAL = "<=";
    internal const string COMPARISON_EQUAL = "=";
    internal const string COMPARISON_GREATER_OR_EQUAL = ">=";
    internal const string COMPARISON_GREATER = ">";

    /* A range of scores: its two bounds around this, either left out, or one number for both. */
    internal const string RANGE_SEPARATOR = "..";

    /* return. */
    internal const string FAIL = "fail";

    /* function, for a macro function's arguments. */
    internal const string WITH = "with";

    /* data. */
    internal const string MODIFY = "modify";
    internal const string VALUE = "value";
    internal const string FROM = "from";
    internal const string STRING = "string";

    /* gamerule. Game rules are named in snake_case. max_command_sequence_length is the most commands one
     * top-level execution runs, which a world that does not set it holds as its default. */
    internal const string RULE_MAX_COMMAND_SEQUENCE_LENGTH = "max_command_sequence_length";
    internal const int DEFAULT_MAX_COMMAND_SEQUENCE_LENGTH = 65_536;

    /* schedule. A time in ticks is written with this unit. */
    internal const string CLEAR = "clear";
    internal const char TICKS_UNIT = 't';

    /* The message of "say", which the game reads only up to MAX_MESSAGE_LENGTH long, and in which SELECTOR_START
     * followed by one of SELECTOR_KINDS starts a selector, which the names it selects replace. */
    internal const int MAX_MESSAGE_LENGTH = 256;
    internal const char SELECTOR_START = '@';
    internal const string SELECTOR_KINDS = "parsen";

    /* A macro line, which starts with '$', and each macro argument in it. */
    internal const char MACRO_LINE_START = '$';
    internal const string MACRO_ARGUMENT_START = "$(";
    internal const char MACRO_ARGUMENT_END = ')';

    /* A line of a function's file: the game splits a file into lines at LINE_BREAKS, trims each line of every
     * character up to LAST_TRIMMED, spaces and control characters, at both ends, and joins a line ending in
     * LINE_CONTINUATION with the next one. */
    internal const string LINE_BREAKS = "\n\r";
    internal const char LAST_TRIMMED = ' ';
    internal const char LINE_CONTINUATION = '\\';

    /* An NBT path: a key, the keys of the compounds below it, each after PATH_KEY_SEPARATOR, and indexes of lists
     * between PATH_INDEX_START and PATH_INDEX_END. */
    internal const char PATH_KEY_SEPARATOR = '.';
    internal const char PATH_INDEX_START = '[';
    internal const char PATH_INDEX_END = ']';

    /* SNBT. */
    internal const char COMPOUND_START = '{';
    internal const char COMPOUND_END = '}';
    internal const char COMPOUND_KEY_SEPARATOR = ':';
    internal const char COMPOUND_ENTRY_SEPARATOR = ',';
    internal const char LIST_START = '[';
    internal const char LIST_END = ']';
    internal const char LIST_ELEMENT_SEPARATOR = ',';
}
