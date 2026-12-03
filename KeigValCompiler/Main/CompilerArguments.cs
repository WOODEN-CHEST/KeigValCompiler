using KeigValCompiler.Main.Commandline;
using KeigValCompiler.Main.Project;

namespace KeigValCompiler.Main;

/* Every argument the compiler accepts on the command line, as spec/arguments.md describes them: the project's
 * directory; one argument for each of the project's settings, named after its key, which overrides the value the
 * project's file gives; and the options of one run. Adding an option takes a property here, a line registering it
 * in the constructor, and reading its value in CompilerOptions; a setting takes its ProjectSetting, and a line in
 * the constructor making its argument. The help text is built from what is registered, so it needs no changes of
 * its own. */
internal class CompilerArguments
{
    // Fields.
    internal CommandlineArgumentRepository Repository { get; } = new();

    /* Positional. */
    internal CommandlinePositionalArgument<string> ProjectDirectory { get; } = new("project directory",
        new DirectoryPathValueParser(isExistenceRequired: true),
        $"Directory holding the project: its source files, searched with its subdirectories, and its settings' "
            + $"file, \"{ProjectFileSyntax.FILE_NAME}\", if it has one.");

    /* Settings, each overriding the value the project's file gives, by setting. */
    internal IReadOnlyDictionary<ProjectSetting, CommandlineOption<string>> Settings => _settings;

    /* Options of one run. */
    internal CommandlineFlag Help { get; } = new("help", 'h', "Prints this help text and exits.");

    internal CommandlineOption<string> Library { get; } = new("library", 'l', "directory",
        isRepeatable: false,
        new DirectoryPathValueParser(isExistenceRequired: true),
        "Directory holding the standard library's source files, read before the project's own. If not given, "
            + "the copy placed beside the compiler when it was built is used. Only needed when working on "
            + "the library itself.");

    internal CommandlineFlag ParseOnly { get; } = new("parse-only", null,
        "Stops after reading the source files, reporting only mistakes in how they are written, not what "
            + "they refer to. Code naming types it never declares, as tests/test.kgvl does, passes this way. No "
            + "setting is needed or read.");

    internal CommandlineFlag CheckOnly { get; } = new("check-only", null,
        "Stops after checking the code, and writes nothing. No setting is needed or read.");


    // Private fields.
    private readonly Dictionary<ProjectSetting, CommandlineOption<string>> _settings = new();


    // Constructors.
    internal CompilerArguments()
    {
        Repository.Register(ProjectDirectory);
        AddSetting(ProjectSetting.Name, null, "name", "The project's name, which the datapack's directory is "
            + "named after.");
        AddSetting(ProjectSetting.Description, null, "text", "The project's description, which the datapack "
            + "shows in the game.");
        AddSetting(ProjectSetting.Version, null, "version", "The project's version, one to "
            + $"{ProjectFileSyntax.VERSION_MAX_PARTS} whole numbers separated by "
            + $"'{ProjectFileSyntax.VERSION_SEPARATOR}'.");
        AddSetting(ProjectSetting.NameSpace, null, "namespace", "The project's namespace, part of the name of "
            + "everything the datapack declares to the game.");
        AddSetting(ProjectSetting.OutputDirectory, 'o', "directory", "Directory the datapack's own directory is "
            + "written into, relative to the working directory here.");
        AddSetting(ProjectSetting.MainClass, null, "class", "Full name of the class holding the function named "
            + $"{KGVL.ENTRY_POINT_NAME} which the datapack runs when it is loaded, needed when the code has more "
            + "than one.");
        AddSetting(ProjectSetting.CheckedArithmetic, null, "true|false", "Whether integer arithmetic is checked "
            + $"by default, as if all of the project's code were written inside \"{KGVL.KEYWORD_CHECKED}\"; the "
            + "standard library's code stays unchecked.");
        AddSetting(ProjectSetting.OptimizationLevel, 'O', "level", "How much the compiler optimizes, from 0, "
            + "nothing, to 2, everything it can.");
        AddSetting(ProjectSetting.SecurityLevel, 'S', "level", "How much the datapack checks for values it does "
            + "not expect, from 0, nothing, to 2, everything it can.");
        AddSetting(ProjectSetting.CommandLimit, null, "count", "The most commands one operation of the datapack, "
            + $"such as the one running {KGVL.ENTRY_POINT_NAME} when it is loaded, may run, from "
            + $"{ProjectFileSyntax.MIN_COMMAND_LIMIT} to {ProjectFileSyntax.MAX_COMMAND_LIMIT}, "
            + $"{ProjectFileSyntax.DEFAULT_COMMAND_LIMIT} if not given. While the operation runs, the datapack sets "
            + "the game rule max_command_sequence_length to it, unless the compiler can show that the operation "
            + "stays within both it and the rule's default, and an operation reaching it stops the datapack for "
            + "good.");
        Repository.Register(Help);
        Repository.Register(Library);
        Repository.Register(ParseOnly);
        Repository.Register(CheckOnly);
    }


    // Internal methods.
    /* Each setting's argument's name, as messages name it. */
    internal IReadOnlyDictionary<ProjectSetting, string> GetSettingNames()
    {
        return _settings.ToDictionary(pair => pair.Key, pair => pair.Value.DisplayName);
    }


    // Private methods.
    /* A setting's argument, named after its key, which it describes as overriding the project file's value. */
    private void AddSetting(ProjectSetting setting, char? shortName, string valueName, string description)
    {
        string LongName = setting.Key.Replace(ProjectFileSyntax.KEY_WORD_SEPARATOR,
            CommandlineSyntax.NAME_WORD_SEPARATOR);
        CommandlineOption<string> Argument = new(LongName, shortName, valueName, isRepeatable: false,
            new TextValueParser(),
            $"{description} Overrides \"{setting.Key}\" of \"{ProjectFileSyntax.FILE_NAME}\".");
        _settings.Add(setting, Argument);
        Repository.Register(Argument);
    }
}
