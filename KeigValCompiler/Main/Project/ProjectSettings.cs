using KeigValCompiler.Error;

namespace KeigValCompiler.Main.Project;

/* A project's settings, read from its file and the command line and checked: every mandatory one given, and each
 * value one its setting can take. The output directory is a full path. Where the main class was given is kept for
 * the messages about it: the setting's source, as they name it, and the place they are at, its line of the
 * project's file, or none for the command line. */
internal sealed class ProjectSettings
{
    // Internal fields.
    internal required string ProjectDirectory { get; init; }
    internal required string Name { get; init; }
    internal required string Description { get; init; }
    internal required string Version { get; init; }
    internal required string NameSpace { get; init; }
    internal required string OutputDirectory { get; init; }
    internal required string? MainClass { get; init; }
    internal required string? MainClassSource { get; init; }
    internal required CompilerMessageLocation MainClassLocation { get; init; }
    internal required bool IsCheckedArithmetic { get; init; }
    internal required int OptimizationLevel { get; init; }
    internal required int SecurityLevel { get; init; }

    /* The most commands one operation of the datapack may run. */
    internal required int CommandLimit { get; init; }

    /* The directory the datapack is written into: one of its own, named after the project, in the output
     * directory. */
    internal string DataPackDirectory => Path.Combine(OutputDirectory, Name);
}
