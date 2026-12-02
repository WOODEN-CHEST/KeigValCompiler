using KeigValCompiler.Main.Commandline;
using KeigValCompiler.Main.Project;

namespace KeigValCompiler.Main;

/* What one run of the compiler was told on the command line: the project's directory, where the standard library
 * is read from, whether to stop early, and the project's settings the command line gives, by setting, as written,
 * which the project's settings reader checks with those of the project's file. */
internal class CompilerOptions
{
    // Static fields.
    /* The name the standard library's directory has beside the compiler. KeigValCompiler.csproj copies
     * the library there under this name, so the two must be changed together. */
    internal const string DEFAULT_LIBRARY_DIRECTORY_NAME = "library-stubs";


    // Internal fields.
    internal string ProjectDirectory { get; private init; }
    internal string LibraryDirectory { get; private init; }
    internal bool IsParseOnly { get; private init; }
    internal bool IsCheckOnly { get; private init; }
    internal IReadOnlyDictionary<ProjectSetting, string> SettingArguments { get; private init; }

    /* Whether the project's settings are read: not when stopping after parsing or checking, which need none. */
    internal bool IsGenerating => !IsParseOnly && !IsCheckOnly;


    // Constructors.
    /* Only to be built from a command line which parsed with no errors, since that is what guarantees
     * every required argument is present and every given value is valid. */
    internal CompilerOptions(CommandlineParseResult parseResult, CompilerArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(parseResult, nameof(parseResult));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));

        ProjectDirectory = parseResult.GetValue(arguments.ProjectDirectory);
        LibraryDirectory = parseResult.GetValueOrDefault(arguments.Library,
            Path.Combine(AppContext.BaseDirectory, DEFAULT_LIBRARY_DIRECTORY_NAME));
        IsParseOnly = parseResult.IsPresent(arguments.ParseOnly);
        IsCheckOnly = parseResult.IsPresent(arguments.CheckOnly);

        Dictionary<ProjectSetting, string> Settings = new();
        foreach ((ProjectSetting Setting, CommandlineOption<string> Argument) in arguments.Settings)
        {
            if (parseResult.IsPresent(Argument))
            {
                Settings.Add(Setting, parseResult.GetValueOrDefault(Argument, string.Empty));
            }
        }
        SettingArguments = Settings;
    }
}
