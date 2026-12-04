namespace KeigValCompiler.Main.Project;

/* What a project's file is called, the keys of its settings, and the values they take that are written as text,
 * as spec/kgvl-project-json.md describes them. */
internal static class ProjectFileSyntax
{
    public const string FILE_NAME = "kgvl-project.json";

    public const string KEY_NAME = "name";
    public const string KEY_DESCRIPTION = "description";
    public const string KEY_VERSION = "version";
    public const string KEY_NAMESPACE = "namespace";
    public const string KEY_OUTPUT_DIRECTORY = "output_directory";
    public const string KEY_MAIN_CLASS = "main_class";
    public const string KEY_CHECKED_ARITHMETIC = "checked_arithmetic";
    public const string KEY_OPTIMIZATION_LEVEL = "optimization_level";
    public const string KEY_SECURITY_LEVEL = "security_level";
    public const string KEY_COMMAND_LIMIT = "command_limit";

    /* A key's words are joined by this, where a command-line argument's are joined by '-'. */
    public const char KEY_WORD_SEPARATOR = '_';

    public const string VALUE_TRUE = "true";
    public const string VALUE_FALSE = "false";
    public const char VERSION_SEPARATOR = '.';
    public const int VERSION_MAX_PARTS = 4;

    public const string DEFAULT_DESCRIPTION = "";
    public const string DEFAULT_VERSION = "1";
    public const string DEFAULT_OUTPUT_DIRECTORY = "build";
    public const int DEFAULT_LEVEL = 1;
    public const int MIN_LEVEL = 0;
    public const int MAX_LEVEL = 2;

    /* The most commands one operation of the datapack may run: at least 256, so that the raising function, which
     * runs under it after the program, always raises the game rule for the end function, which then restores it and
     * marks a datapack the limit stopped, and at most what the game rule max_command_sequence_length holds. */
    public const int DEFAULT_COMMAND_LIMIT = 33_554_432;
    public const int MIN_COMMAND_LIMIT = 256;
    public const int MAX_COMMAND_LIMIT = int.MaxValue;

    /* The characters a namespace of the game is made of: lowercase letters, digits, '_', '-' and '.'. */
    public const string NAMESPACE_EXTRA_CHARACTERS = "_-.";
}
