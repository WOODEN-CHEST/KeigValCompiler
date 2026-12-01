namespace KeigValCompiler.Main.Project;

/* A setting's value as it was given, read as the kind its setting takes, with where it was given: at a line of
 * the project's file, or by an argument of the command line. */
internal sealed record ProjectSettingValue(object Value, string? FilePath, int Line, string? ArgumentName)
{
    // Internal fields.
    internal bool IsFromFile => FilePath != null;
}
