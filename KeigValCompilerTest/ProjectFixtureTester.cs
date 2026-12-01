using KeigValCompiler.Error;

namespace KeigValCompilerTest;

/* Compiles each project of a directory of them, as "dotnet run" would, writing its datapack into a directory of
 * the tests' own. A project holding an "expected" directory has to compile with no message, into a datapack of
 * exactly the files that directory holds, with the same contents. A project holding none has to report what the
 * comments at the top of its files list, as the other fixtures do, and nothing without a file. Each project is a
 * test. */
internal class ProjectFixtureTester : ICodeTester
{
    // Static fields.
    private const string EXPECTED_DIRECTORY_NAME = "expected";
    private const string SOURCE_FILE_PATTERN = "*.kgvl";
    private const string ALL_FILES_PATTERN = "*";
    private const char PATH_SEPARATOR = '/';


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


    // Private methods.
    /* Why a project's compilation is not what it expects, or null when it is. */
    private string? CheckProject(string projectDirectory)
    {
        string OutputDirectory = Path.Combine(Path.GetTempPath(), $"kgvl-project-{Guid.NewGuid():N}");
        try
        {
            List<CompilerMessage> Messages = TestCompilation.CompileProject(projectDirectory, _libraryDirectory,
                OutputDirectory);
            string ExpectedDirectory = Path.Combine(projectDirectory, EXPECTED_DIRECTORY_NAME);
            return Directory.Exists(ExpectedDirectory) ? CheckOutput(Messages, ExpectedDirectory, OutputDirectory)
                : CheckMessages(projectDirectory, Messages);
        }
        finally
        {
            if (Directory.Exists(OutputDirectory))
            {
                Directory.Delete(OutputDirectory, true);
            }
        }
    }

    /* A project which compiles: no messages, and the datapack exactly as expected, file by file. */
    private string? CheckOutput(List<CompilerMessage> messages, string expectedDirectory, string outputDirectory)
    {
        if (messages.Count > 0)
        {
            return "reported:" + Environment.NewLine + string.Join(Environment.NewLine, messages);
        }
        string? DataPack = FindDataPack(outputDirectory);
        if (DataPack == null)
        {
            return "no datapack's directory, or more than one, was written into the output directory";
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
        return (Problems.Count == 0) ? null : string.Join(Environment.NewLine, Problems);
    }

    /* A project which does not compile: the messages its files' comments list, and none without a file. */
    private string? CheckMessages(string projectDirectory, List<CompilerMessage> messages)
    {
        List<string> Problems = new();
        string[] Files = Directory.GetFiles(projectDirectory, SOURCE_FILE_PATTERN, SearchOption.AllDirectories)
            .Select(Path.GetFullPath).ToArray();
        foreach (string FilePath in Files)
        {
            List<FixtureMessage> Listed = FixtureHeader.Read(FilePath).Entries.ToList();
            List<FixtureMessage> Reported = messages.Where(message => message.Location.HasFilePath
                && (Path.GetFullPath(message.Location.FilePath!) == FilePath)).Select(FixtureMessage.Of).ToList();
            foreach (FixtureMessage Entry in Listed.ToList())
            {
                if (Reported.Remove(Entry))
                {
                    Listed.Remove(Entry);
                }
            }
            Problems.AddRange(Listed.Select(entry => $"expected but not reported: {entry}"));
            Problems.AddRange(Reported.Select(entry => $"reported but not expected: {entry}"));
        }
        Problems.AddRange(messages.Where(message => !message.Location.HasFilePath
            || !Files.Contains(Path.GetFullPath(message.Location.FilePath!)))
            .Select(message => $"reported outside the project's files: {message}"));
        return (Problems.Count == 0) ? null : string.Join(Environment.NewLine, Problems);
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
        return new(Projects.Length, Failures.ToArray());
    }
}
