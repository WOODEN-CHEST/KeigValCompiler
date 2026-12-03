namespace KeigValCompiler.Main.Project;

/* A setting of a project: its key in the project's file, the kind of value it takes, and whether every project
 * has to give it. Every setting can also be given on the command line, by an argument named after its key. */
internal sealed class ProjectSetting
{
    // Static fields.
    internal static ProjectSetting Name { get; } = new(ProjectFileSyntax.KEY_NAME, ProjectSettingKind.Text, true);
    internal static ProjectSetting Description { get; } = new(ProjectFileSyntax.KEY_DESCRIPTION,
        ProjectSettingKind.Text, false);
    internal static ProjectSetting Version { get; } = new(ProjectFileSyntax.KEY_VERSION, ProjectSettingKind.Text,
        false);
    internal static ProjectSetting NameSpace { get; } = new(ProjectFileSyntax.KEY_NAMESPACE,
        ProjectSettingKind.Text, true);
    internal static ProjectSetting OutputDirectory { get; } = new(ProjectFileSyntax.KEY_OUTPUT_DIRECTORY,
        ProjectSettingKind.Text, false);
    internal static ProjectSetting MainClass { get; } = new(ProjectFileSyntax.KEY_MAIN_CLASS,
        ProjectSettingKind.Text, false);
    internal static ProjectSetting CheckedArithmetic { get; } = new(ProjectFileSyntax.KEY_CHECKED_ARITHMETIC,
        ProjectSettingKind.Boolean, false);
    internal static ProjectSetting OptimizationLevel { get; } = new(ProjectFileSyntax.KEY_OPTIMIZATION_LEVEL,
        ProjectSettingKind.Integer, false);
    internal static ProjectSetting SecurityLevel { get; } = new(ProjectFileSyntax.KEY_SECURITY_LEVEL,
        ProjectSettingKind.Integer, false);
    internal static ProjectSetting CommandLimit { get; } = new(ProjectFileSyntax.KEY_COMMAND_LIMIT,
        ProjectSettingKind.Integer, false);

    /* Every setting, in the order the project file's description lists them. */
    internal static IReadOnlyList<ProjectSetting> All { get; } = new ProjectSetting[]
    {
        Name, Description, Version, NameSpace, OutputDirectory, MainClass, CheckedArithmetic, OptimizationLevel,
        SecurityLevel, CommandLimit
    };


    // Internal fields.
    internal string Key { get; private init; }
    internal ProjectSettingKind Kind { get; private init; }
    internal bool IsMandatory { get; private init; }


    // Constructors.
    private ProjectSetting(string key, ProjectSettingKind kind, bool isMandatory)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Kind = kind;
        IsMandatory = isMandatory;
    }


    // Inherited methods.
    public override string ToString()
    {
        return Key;
    }
}
