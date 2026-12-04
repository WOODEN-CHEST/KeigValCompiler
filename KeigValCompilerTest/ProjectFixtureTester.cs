using KeigValCompiler.Error;
using KeigValCompiler.Main;
using KeigValCompiler.Main.Project;

namespace KeigValCompilerTest;

/* Compiles each project of a directory of them, as "dotnet run" would, from a copy of it, so that nothing is
 * written into the repository by a project's settings or arguments, as long as no path in them is absolute. The
 * copy is made in a directory of the tests' own, at the path the project has in the repository,
 * "tests-projects/<project>", so that a project can name the directories around it as they are there; it holds
 * every file of the project but those of its "expected" directory, so that a project can hold what a build of it
 * finds already there, as a datapack's directory in "build". The compiler is given the copy's directory, the
 * library's, and then each line of the project's "arguments.txt", when it has one, as an argument of its own,
 * written as it is, unquoted; it runs in the copy's directory as its working directory, which relative paths on
 * the command line are taken from.
 *
 * A project has to report what the comments at the top of its files list, its .kgvl files and its
 * kgvl-project.json, as the other fixtures do, and nothing else: a message in one of its files at the line that
 * file lists, and a message with no place, such as one about the project as a whole, by an entry with no line in
 * any of them. The comments are read from the project's own files, which no compilation can change. A project
 * holding an "expected" directory has to be written into "build", its output directory by default, as the one
 * directory there, of exactly the files that directory holds, with the same contents. A project whose comments
 * list an error has to leave the directory its copy is in as it was, since a compilation which fails writes
 * nothing. Each project is a test.
 *
 * One more test reads the settings of a project directory which is no full path, as the compiler, which always
 * passes a full one, never does: the default output directory then cannot be worked out, which has to be reported
 * as PJ 29 rather than throw. */
internal class ProjectFixtureTester : ICodeTester
{
    // Static fields.
    private const string EXPECTED_DIRECTORY_NAME = "expected";
    private const string OUTPUT_DIRECTORY_NAME = "build";
    private const string ARGUMENTS_FILE_NAME = "arguments.txt";
    private const string SOURCE_FILE_PATTERN = "*.kgvl";
    private const string RELATIVE_DIRECTORY_TEST_NAME = "settings of a project directory which is no full path";
    private const string RELATIVE_PROJECT_DIRECTORY = "a-relative-project-directory";
    private const int DEFAULT_OUTPUT_DIRECTORY_INVALID_CODE = 29;
    private const string ALL_FILES_PATTERN = "*";
    private const char PATH_SEPARATOR = '/';
    private const string LINE_SEPARATOR = "\n";
    private const string WINDOWS_LINE_SEPARATOR = "\r\n";


    // Private fields.
    private readonly string _directory;
    private readonly string _libraryDirectory;


    // Fields.
    public string Name => Path.GetFileName(_directory);


    // Constructors.
    internal ProjectFixtureTester(string directory, string libraryDirectory)
    {
        _directory = Path.GetFullPath(directory ?? throw new ArgumentNullException(nameof(directory)));
        _libraryDirectory = libraryDirectory ?? throw new ArgumentNullException(nameof(libraryDirectory));
    }


    // Private static methods.
    /* The files under a directory, by their path relative to it, written with '/'. */
    private static Dictionary<string, string> ReadFiles(string directory)
    {
        return Directory.GetFiles(directory, ALL_FILES_PATTERN, SearchOption.AllDirectories).ToDictionary(
            path => Path.GetRelativePath(directory, path).Replace(Path.DirectorySeparatorChar, PATH_SEPARATOR),
            path => File.ReadAllText(path));
    }

    /* The one directory the datapack was written into, inside the output directory, or null when there is not
     * exactly one. */
    private static string? FindDataPack(string outputDirectory)
    {
        string[] Directories = Directory.Exists(outputDirectory) ? Directory.GetDirectories(outputDirectory)
            : Array.Empty<string>();
        return (Directories.Length == 1) ? Directories[0] : null;
    }

    /* Copies every file of a project into the directory given, but those of its expected directory. */
    private static void CopyProject(string projectDirectory, string copyDirectory)
    {
        string ExpectedPrefix = Path.Combine(projectDirectory, EXPECTED_DIRECTORY_NAME) + Path.DirectorySeparatorChar;
        IEnumerable<string> Files = Directory.GetFiles(projectDirectory, ALL_FILES_PATTERN,
            SearchOption.AllDirectories).Where(path => !path.StartsWith(ExpectedPrefix, StringComparison.Ordinal));
        Directory.CreateDirectory(copyDirectory);
        foreach (string FilePath in Files)
        {
            string CopyPath = Path.Combine(copyDirectory, Path.GetRelativePath(projectDirectory, FilePath));
            Directory.CreateDirectory(Path.GetDirectoryName(CopyPath)!);
            File.Copy(FilePath, CopyPath);
        }
    }

    /* The arguments a project's arguments file gives, one a line; none when it has no such file. The line break
     * ending the file ends its last argument, rather than starting another. */
    private static List<string> ReadArguments(string projectDirectory)
    {
        string FilePath = Path.Combine(projectDirectory, ARGUMENTS_FILE_NAME);
        if (!File.Exists(FilePath))
        {
            return new();
        }
        string Text = File.ReadAllText(FilePath).Replace(WINDOWS_LINE_SEPARATOR, LINE_SEPARATOR);
        if (Text.EndsWith(LINE_SEPARATOR, StringComparison.Ordinal))
        {
            Text = Text[..^LINE_SEPARATOR.Length];
        }
        return (Text.Length == 0) ? new() : Text.Split(LINE_SEPARATOR).ToList();
    }

    private static string FormatCounts((int Errors, int Warnings) counts)
    {
        return $"{counts.Errors} errors and {counts.Warnings} warnings";
    }

    /* The files whose comments list what a project reports, its .kgvl files and its kgvl-project.json, by their
     * path relative to the project's directory. */
    private static List<string> GetListingFiles(string projectDirectory)
    {
        List<string> Files = Directory.GetFiles(projectDirectory, SOURCE_FILE_PATTERN, SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(projectDirectory, path)).ToList();
        if (File.Exists(Path.Combine(projectDirectory, ProjectFileSyntax.FILE_NAME)))
        {
            Files.Add(ProjectFileSyntax.FILE_NAME);
        }
        return Files;
    }

    /* Takes out of both lists each message listed which was reported, as often as it was. */
    private static void Match(List<FixtureMessage> listed, List<CompilerMessage> reported)
    {
        foreach (FixtureMessage Entry in listed.ToList())
        {
            CompilerMessage? Found = reported.FirstOrDefault(message => FixtureMessage.Of(message) == Entry);
            if (Found != null)
            {
                reported.Remove(Found);
                listed.Remove(Entry);
            }
        }
    }


    // Private methods.
    /* Why a project's compilation is not what it expects, or null when it is. */
    private string? CheckProject(string projectDirectory)
    {
        string TestDirectory = Path.Combine(Path.GetTempPath(), $"kgvl-project-{Guid.NewGuid():N}");
        string CopyDirectory = Path.Combine(TestDirectory, Name, Path.GetFileName(projectDirectory));
        try
        {
            Dictionary<string, FixtureHeader> Headers = GetListingFiles(projectDirectory).ToDictionary(
                path => path, path => FixtureHeader.Read(Path.Combine(projectDirectory, path)));
            CopyProject(projectDirectory, CopyDirectory);
            Dictionary<string, string> Before = ReadFiles(TestDirectory);
            List<CompilerMessage> Messages = CompileInCopy(CopyDirectory);

            List<string> Problems = CheckMessages(Headers, CopyDirectory, Messages);
            string ExpectedDirectory = Path.Combine(projectDirectory, EXPECTED_DIRECTORY_NAME);
            if (Directory.Exists(ExpectedDirectory))
            {
                Problems.AddRange(CheckOutput(ExpectedDirectory,
                    Path.Combine(CopyDirectory, OUTPUT_DIRECTORY_NAME)));
            }
            else if (Headers.Values.Any(header => header.Entries.Any(entry => entry.IsError)))
            {
                Problems.AddRange(CheckUnchanged(Before, ReadFiles(TestDirectory)));
            }
            return (Problems.Count == 0) ? null : string.Join(Environment.NewLine, Problems);
        }
        finally
        {
            if (Directory.Exists(TestDirectory))
            {
                Directory.Delete(TestDirectory, true);
            }
        }
    }

    /* Compiles the copy of a project in its own directory as the working directory, which it was not before and is
     * not after. */
    private List<CompilerMessage> CompileInCopy(string copyDirectory)
    {
        string WorkingDirectory = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(copyDirectory);
        try
        {
            return TestCompilation.CompileProject(copyDirectory, _libraryDirectory, ReadArguments(copyDirectory));
        }
        finally
        {
            Directory.SetCurrentDirectory(WorkingDirectory);
        }
    }

    /* The messages the project's files' comments list, by their path relative to the project's directory, each
     * file's own, as the copy of it was compiled, and those with no place, which an entry with no line in any of
     * them lists; nothing else. */
    private List<string> CheckMessages(Dictionary<string, FixtureHeader> headers, string copyDirectory,
        List<CompilerMessage> messages)
    {
        List<string> Problems = new();
        List<string> Files = new();
        List<FixtureMessage> Placeless = new();
        foreach ((string RelativePath, FixtureHeader Header) in headers)
        {
            string FilePath = Path.GetFullPath(Path.Combine(copyDirectory, RelativePath));
            Files.Add(FilePath);
            List<FixtureMessage> Listed = Header.Entries.ToList();
            List<CompilerMessage> Reported = messages.Where(message => message.Location.HasFilePath
                && (Path.GetFullPath(message.Location.FilePath!) == FilePath)).ToList();
            Match(Listed, Reported);
            Placeless.AddRange(Listed.Where(entry => entry.Line == CompilerMessageLocation.LINE_UNKNOWN));
            Problems.AddRange(Listed.Where(entry => entry.Line != CompilerMessageLocation.LINE_UNKNOWN)
                .Select(entry => $"expected but not reported: {entry}"));
            Problems.AddRange(Reported.Select(message => $"reported but not expected: {message}"));

            int ListedErrors = Header.Entries.Count(entry => entry.IsError);
            (int Errors, int Warnings) ListedCounts = (ListedErrors, Header.Entries.Count - ListedErrors);
            if ((Header.StatedFileCounts != null) && (Header.StatedFileCounts != ListedCounts))
            {
                Problems.Add($"the comment of {RelativePath} states {FormatCounts(Header.StatedFileCounts.Value)}, "
                    + $"but lists {FormatCounts(ListedCounts)}");
            }
        }

        List<CompilerMessage> WithoutPlace = messages.Where(message => !message.Location.HasFilePath).ToList();
        Match(Placeless, WithoutPlace);
        Problems.AddRange(Placeless.Select(entry => $"expected but not reported: {entry}"));
        Problems.AddRange(WithoutPlace.Select(message => $"reported but not expected: {message}"));
        Problems.AddRange(messages.Where(message => message.Location.HasFilePath
            && !Files.Contains(Path.GetFullPath(message.Location.FilePath!)))
            .Select(message => $"reported outside the project's files: {message}"));
        return Problems;
    }

    /* The datapack, which has to be exactly as expected, file by file. */
    private List<string> CheckOutput(string expectedDirectory, string outputDirectory)
    {
        string? DataPack = FindDataPack(outputDirectory);
        if (DataPack == null)
        {
            return new() { "no datapack's directory, or more than one, was written into the output directory" };
        }

        Dictionary<string, string> Expected = ReadFiles(expectedDirectory);
        Dictionary<string, string> Written = ReadFiles(DataPack);
        List<string> Problems = new();
        Problems.AddRange(Expected.Keys.Except(Written.Keys).Order(StringComparer.Ordinal)
            .Select(path => $"expected but not written: {path}"));
        Problems.AddRange(Written.Keys.Except(Expected.Keys).Order(StringComparer.Ordinal)
            .Select(path => $"written but not expected: {path}"));
        foreach (string RelativePath in Expected.Keys.Intersect(Written.Keys).Order(StringComparer.Ordinal)
            .Where(path => Expected[path] != Written[path]))
        {
            Problems.Add($"{RelativePath} differs. Expected:{Environment.NewLine}{Expected[RelativePath]}"
                + $"{Environment.NewLine}Written:{Environment.NewLine}{Written[RelativePath]}");
        }
        return Problems;
    }

    /* The files around a project expected to fail, which have to be as they were before it was compiled. */
    private List<string> CheckUnchanged(Dictionary<string, string> before, Dictionary<string, string> after)
    {
        List<string> Problems = new();
        Problems.AddRange(before.Keys.Except(after.Keys).Order(StringComparer.Ordinal)
            .Select(path => $"the compilation deleted {path}"));
        Problems.AddRange(after.Keys.Except(before.Keys).Order(StringComparer.Ordinal)
            .Select(path => $"the compilation wrote {path}"));
        Problems.AddRange(before.Keys.Intersect(after.Keys).Order(StringComparer.Ordinal)
            .Where(path => before[path] != after[path])
            .Select(path => $"the compilation changed {path}"));
        return Problems;
    }


    // Inherited methods.
    public TestResults Test()
    {
        string[] Projects = Directory.GetDirectories(_directory).Order(StringComparer.Ordinal).ToArray();
        List<FailedTestResult> Failures = new();
        foreach (string Project in Projects)
        {
            string? Problems = CheckProject(Project);
            if (Problems != null)
            {
                Failures.Add(new(Path.GetFileName(Project), Problems));
            }
        }
        string? RelativeProblem = CheckRelativeProjectDirectory();
        if (RelativeProblem != null)
        {
            Failures.Add(new(RELATIVE_DIRECTORY_TEST_NAME, RelativeProblem));
        }
        return new(Projects.Length + 1, Failures.ToArray());
    }

    /* The settings of a project directory which is no full path, with nothing given: the default output directory
     * cannot be worked out from it, which has to be reported as PJ 29, not thrown. Null when it is. */
    private static string? CheckRelativeProjectDirectory()
    {
        CompilerMessageCollection Messages = new();
        try
        {
            new ProjectSettingsReader(new ErrorRepository(), Messages).Read(RELATIVE_PROJECT_DIRECTORY,
                new Dictionary<ProjectSetting, string>(), new CompilerArguments().GetSettingNames());
        }
        catch (Exception e)
        {
            return $"reading the settings threw {e.GetType().Name}: {e.Message}";
        }
        bool IsReported = Messages.Any(message => message.IsError
            && (message.Definition?.Category == CompilerMessageCategory.Project)
            && (message.Definition.Code == DEFAULT_OUTPUT_DIRECTORY_INVALID_CODE));
        return IsReported ? null : "PJ 29 was not reported; reported: "
            + string.Join("; ", Messages.Select(message => message.Message));
    }
}
