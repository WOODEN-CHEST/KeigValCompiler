using System.Diagnostics;
using KeigValCompiler.Error;

namespace KeigValCompilerTest;

/* Checks that the work of turning code into a datapack grows gently with how deeply the code is nested, on programs
 * written for it in four shapes: loops, each with a branch holding a "break" and a "return"; the same loops with
 * the "return" calling the function again; branches, each with a "return"; and branches each holding a statement
 * and a loop, the innermost loop returning, so that each branch is written in a function of its own. Each shape is
 * compiled as a whole project, its datapack written, at depths from 6 to 40, and fails when it reports a message,
 * when a step takes longer than TIME_LIMIT, or when it takes longer than GROWTH_FLOOR and more than twice as long
 * as the step before, the first step, which also pays for the compiler's first run, being held to the limit alone.
 * The steps of a shape stop at the first which fails, and are a few levels apart where the code is shallow, so that
 * work which doubles with each level, which would take hours and all the memory 40 levels deep, is caught about 15
 * levels deep, within seconds and a few hundred megabytes. The projects are written to a directory of their own and
 * removed afterwards. */
internal class GenerationDepthTester : ICodeTester
{
    // Static fields.
    private static readonly int[] DEPTHS = { 6, 9, 12, 15, 20, 30, 40 };
    private static readonly TimeSpan TIME_LIMIT = TimeSpan.FromSeconds(2);

    /* How long a step may take before taking twice as long as the step before it counts as growing too fast, which
     * leaves room for the time a compilation takes whatever its code, and for the machine pausing once. */
    private static readonly TimeSpan GROWTH_FLOOR = TimeSpan.FromSeconds(0.5);
    private const double GROWTH_LIMIT = 2;
    private const int MESSAGES_SHOWN = 5;
    private const string PROJECT_FILE_NAME = "kgvl-project.json";
    private const string PROJECT_FILE = "{ \"name\": \"depth\", \"namespace\": \"depth\" }";
    private const string SOURCE_FILE_NAME = "Program.kgvl";
    private const string INDENT = "    ";

    private static readonly (string Name, Func<int, string> Write)[] SHAPES = new (string, Func<int, string>)[]
    {
        ("loops", depth => WriteLoops(depth, false)),
        ("loops calling the function again", depth => WriteLoops(depth, true)),
        ("branches", WriteBranches),
        ("branches holding loops", WriteBranchLoops)
    };


    // Private fields.
    private readonly string _libraryDirectory;


    // Fields.
    public string Name => "Generation depth";


    // Constructors.
    internal GenerationDepthTester(string libraryDirectory)
    {
        _libraryDirectory = libraryDirectory ?? throw new ArgumentNullException(nameof(libraryDirectory));
    }


    // Private static methods.
    private static string Indent(int level) => string.Concat(Enumerable.Repeat(INDENT, level));

    /* A program whose Main calls Run, whose body is the code given after a local "a" is declared, which it then
     * returns. */
    private static string InRun(string code)
    {
        return string.Join(Environment.NewLine, "namespace Depth;", "public class Program", "{",
            "    public static void Main()", "    {", "        int r = Run(3);", "    }",
            "    private static int Run(int x)", "    {", "        int a = 0;", code, "        return a;", "    }",
            "}");
    }

    /* Loops nested in each other, each one's body a branch which breaks and returns, then the next loop. */
    private static string WriteLoops(int depth, bool isCallingAgain)
    {
        List<string> Lines = new();
        for (int Level = 0; Level < depth; Level++)
        {
            string At = Indent(2 + (2 * Level));
            string Value = isCallingAgain ? "a + Run(x - 1)" : "a";
            Lines.Add($"{At}for (int i{Level} = 0; i{Level} < 3; i{Level}++)");
            Lines.Add($"{At}{{");
            Lines.Add($"{At}    if (x > {Level})");
            Lines.Add($"{At}    {{");
            Lines.Add($"{At}        a++;");
            Lines.Add($"{At}        if (a == {Level * 5}) break;");
            Lines.Add($"{At}        if (a == {(Level * 3) + 1}) return {Value};");
            Lines.Add($"{At}    }}");
        }
        for (int Level = depth - 1; Level >= 0; Level--)
        {
            Lines.Add($"{Indent(2 + (2 * Level))}}}");
        }
        return InRun(string.Join(Environment.NewLine, Lines));
    }

    /* Branches nested in each other, each one's body a statement, a branch which returns, then the next branch. */
    private static string WriteBranches(int depth)
    {
        List<string> Lines = new();
        for (int Level = 0; Level < depth; Level++)
        {
            Lines.Add($"{Indent(2 + Level)}if (x > {Level})");
            Lines.Add($"{Indent(2 + Level)}{{");
            Lines.Add($"{Indent(3 + Level)}a += {Level + 1};");
            Lines.Add($"{Indent(3 + Level)}if (a == {Level * 7}) return a;");
        }
        for (int Level = depth - 1; Level >= 0; Level--)
        {
            Lines.Add($"{Indent(3 + Level)}a *= 3;");
            Lines.Add($"{Indent(2 + Level)}}}");
        }
        return InRun(string.Join(Environment.NewLine, Lines));
    }

    /* Branches nested in each other, each one's body a statement and a loop holding the next branch, the innermost
     * loop's body returning. */
    private static string WriteBranchLoops(int depth)
    {
        List<string> Lines = new();
        for (int Level = 0; Level < depth; Level++)
        {
            string At = Indent(2 + (2 * Level));
            Lines.Add($"{At}if (x > {Level})");
            Lines.Add($"{At}{{");
            Lines.Add($"{At}    a += {Level + 1};");
            Lines.Add($"{At}    for (int i{Level} = 0; i{Level} < 2; i{Level}++)");
            Lines.Add($"{At}    {{");
        }
        Lines.Add($"{Indent(2 + (2 * depth))}if (a == 7) return a;");
        Lines.Add($"{Indent(2 + (2 * depth))}a++;");
        for (int Level = depth - 1; Level >= 0; Level--)
        {
            string At = Indent(2 + (2 * Level));
            Lines.Add($"{At}    }}");
            Lines.Add($"{At}}}");
        }
        return InRun(string.Join(Environment.NewLine, Lines));
    }


    // Private methods.
    /* Compiles a project of one source file, which writes its datapack, and gives its messages. */
    private List<CompilerMessage> CompileProject(string source)
    {
        string ProjectDirectory = Path.Combine(Path.GetTempPath(), $"kgvl-generation-depth-{Guid.NewGuid():N}");
        Directory.CreateDirectory(ProjectDirectory);
        try
        {
            File.WriteAllText(Path.Combine(ProjectDirectory, PROJECT_FILE_NAME), PROJECT_FILE);
            File.WriteAllText(Path.Combine(ProjectDirectory, SOURCE_FILE_NAME), source);
            return TestCompilation.CompileProject(ProjectDirectory, _libraryDirectory, Array.Empty<string>());
        }
        finally
        {
            Directory.Delete(ProjectDirectory, true);
        }
    }

    /* A shape compiled at each depth in turn, stopping at the first which reports a message or takes too long. */
    private FailedTestResult? CheckShape(string shapeName, Func<int, string> write)
    {
        string TestName = $"{shapeName} from {DEPTHS[0]} to {DEPTHS[^1]} deep, each within "
            + $"{TIME_LIMIT.TotalSeconds} seconds";
        TimeSpan Previous = TimeSpan.Zero;
        foreach (int Depth in DEPTHS)
        {
            Stopwatch Watch = Stopwatch.StartNew();
            List<CompilerMessage> Messages = CompileProject(write(Depth));
            Watch.Stop();
            if (Messages.Count > 0)
            {
                return new(TestName, $"{Depth} deep, the compiler reported:" + Environment.NewLine
                    + string.Join(Environment.NewLine, Messages.Take(MESSAGES_SHOWN)));
            }
            bool IsGrowingTooFast = (Previous > TimeSpan.Zero) && (Watch.Elapsed > GROWTH_FLOOR)
                && (Watch.Elapsed > Previous * GROWTH_LIMIT);
            if ((Watch.Elapsed > TIME_LIMIT) || IsGrowingTooFast)
            {
                return new(TestName, $"{Depth} deep took {Watch.Elapsed.TotalSeconds:0.00} seconds, the step "
                    + $"before {Previous.TotalSeconds:0.00}, so its work grows too fast with how deeply the code is "
                    + "nested; the deeper steps were not run.");
            }
            Previous = Watch.Elapsed;
        }
        return null;
    }


    // Inherited methods.
    public TestResults Test()
    {
        FailedTestResult?[] Results = SHAPES.Select(shape => CheckShape(shape.Name, shape.Write)).ToArray();
        return new(Results.Length, Results.OfType<FailedTestResult>().ToArray());
    }
}
