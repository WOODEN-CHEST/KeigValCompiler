using KeigValCompiler.Error;

namespace KeigValCompilerTest;

/* Checks the limit on how deeply code may be nested, on sources written for it, one for each way of nesting:
 * brackets, "checked" and "unchecked", operators of each kind, calls, member chains, lambdas, initializers,
 * interpolated strings, blocks and other statements, types, type arguments and array ranks. Each compiles 250
 * levels deep, which costs at most two levels apiece and so stays under the limit, and gives the limit's error
 * alone 100,000 deep, where before the limit each ran out of stack or took minutes. Blocks are also checked at the
 * limit exactly. The sources are written to a directory of their own and removed afterwards. */
internal class NestingDepthTester : ICodeTester
{
    // Static fields.
    /* NestingDepth's limit, which a change there has to be matched by here. */
    private const int DEPTH_LIMIT = 512;
    /* The type and the method holding the blocks are the first two levels. */
    private const int BLOCKS_AT_LIMIT = DEPTH_LIMIT - 2;
    private const int SHALLOW_DEPTH = 250;
    private const int DEEP_DEPTH = 100_000;
    private const int MESSAGES_SHOWN = 5;
    private const string SOURCE_FILE_PREFIX = "SF";
    private const int TOO_DEEP_CODE = 5;

    private static readonly (string Name, Func<int, string> Write)[] SHAPES = new (string, Func<int, string>)[]
    {
        ("brackets", depth => InMethod($"int x = {Repeat("(", depth)}1{Repeat(")", depth)};")),
        ("checked values", depth => InMethod($"int x = {Repeat("checked(", depth)}1{Repeat(")", depth)};")),
        ("unary operators", depth => InMethod($"int x = {Repeat("~", depth)}1;")),
        ("casts", depth => InMethod($"int x = {Repeat("(int)", depth)}1;")),
        ("binary operators", depth => InMethod($"int x = 1{Repeat(" + 1", depth)};")),
        ("assignments", depth => InMethod($"int a = 0; a = {Repeat("a = ", depth)}1;")),
        ("conditional values", depth => InMethod($"int x = {Repeat("true ? 1 : ", depth)}1;")),
        ("nested calls", depth => InMethod($"int x = {Repeat("F(", depth)}1{Repeat(")", depth)};")),
        ("member chains", depth => InMethod($"C x = this{Repeat(".N", depth)};")),
        ("call chains", depth => InMethod($"C x = this{Repeat(".G()", depth)};")),
        ("conditional accesses", depth => InMethod($"C x = this{Repeat("?.N", depth)};")),
        ("null coalescing", depth => InMethod($"C x = N{Repeat(" ?? N", depth)};")),
        ("lambdas", depth => InMethod($"object f = {Repeat("x => ", depth)}1;")),
        ("array initializers", depth => InMethod($"object o = {Repeat("new[] { ", depth)}1{Repeat(" }", depth)};")),
        ("interpolated strings", depth => InMethod($"string s = {Repeat("$\"{", depth)}1{Repeat("}\"", depth)};")),
        ("switch expressions", depth => InMethod($"int x = 1{Repeat(" switch { _ => 1 }", depth)};")),
        ("blocks", WriteBlocks),
        ("unchecked blocks", depth => InMethod(Repeat("unchecked { ", depth) + Repeat("} ", depth))),
        ("else ifs", depth => InMethod("if (true) { }" + Repeat(" else if (true) { }", depth))),
        ("nested ifs", depth => InMethod(Repeat("if (true) ", depth) + "{ }")),
        ("nested loops", depth => InMethod(Repeat("while (false) ", depth) + "{ }")),
        ("nested types", depth => "namespace Depth;" + Environment.NewLine
            + string.Concat(Enumerable.Range(0, depth).Select(index => $"public class T{index} {{ "))
            + Repeat("} ", depth)),
        ("type arguments", depth => InClass($"public {Repeat("G<", depth)}int{Repeat(">", depth)} Field;")
            + Environment.NewLine + "public class G<T> { }"),
        ("array ranks", depth => InClass($"public int{Repeat("[]", depth)} Field;"))
    };


    // Private fields.
    private readonly string _libraryDirectory;


    // Fields.
    public string Name => "Nesting depth";


    // Constructors.
    internal NestingDepthTester(string libraryDirectory)
    {
        _libraryDirectory = libraryDirectory ?? throw new ArgumentNullException(nameof(libraryDirectory));
    }


    // Private static methods.
    private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    /* A class with what the shapes need: a field and functions to chain and call. */
    private static string InClass(string members)
    {
        return string.Join(Environment.NewLine, "namespace Depth;", "public class C", "{", "    public C N;",
            "    public static int F(int v) => v;", "    public C G() => this;", "    " + members, "}");
    }

    private static string InMethod(string body) => InClass($"public void M() {{ {body} }}");

    private static string WriteBlocks(int depth) => InMethod(Repeat("{", depth) + Repeat("}", depth));


    // Private methods.
    private List<CompilerMessage> Compile(string source)
    {
        string SourceDirectory = Path.Combine(Path.GetTempPath(), $"kgvl-nesting-{Guid.NewGuid():N}");
        Directory.CreateDirectory(SourceDirectory);
        try
        {
            File.WriteAllText(Path.Combine(SourceDirectory, "nesting.kgvl"), source);
            return TestCompilation.Compile(SourceDirectory, _libraryDirectory, false);
        }
        finally
        {
            Directory.Delete(SourceDirectory, true);
        }
    }

    private FailedTestResult? CheckCompiles(string testName, string source)
    {
        List<CompilerMessage> Messages = Compile(source);
        if (Messages.Count == 0)
        {
            return null;
        }
        return new($"{testName} compiles", string.Join(Environment.NewLine, Messages.Take(MESSAGES_SHOWN)));
    }

    private FailedTestResult? CheckTooDeep(string testName, string source)
    {
        List<CompilerMessage> Messages = Compile(source);
        bool IsOneTooDeep = (Messages.Count == 1)
            && (Messages[0].Definition?.Category.Prefix == SOURCE_FILE_PREFIX)
            && (Messages[0].Definition?.Code == TOO_DEEP_CODE);
        if (IsOneTooDeep)
        {
            return null;
        }
        return new($"{testName} gives {SOURCE_FILE_PREFIX} {TOO_DEEP_CODE} alone",
            string.Join(Environment.NewLine, Messages.Take(MESSAGES_SHOWN)));
    }


    // Inherited methods.
    public TestResults Test()
    {
        List<FailedTestResult?> Results = new()
        {
            CheckCompiles($"blocks {BLOCKS_AT_LIMIT} deep in a method, the type and the method being the first two "
                + $"of {DEPTH_LIMIT} levels", WriteBlocks(BLOCKS_AT_LIMIT)),
            CheckTooDeep($"blocks {BLOCKS_AT_LIMIT + 1} deep in a method", WriteBlocks(BLOCKS_AT_LIMIT + 1))
        };
        foreach ((string ShapeName, Func<int, string> Write) in SHAPES)
        {
            Results.Add(CheckCompiles($"{ShapeName} {SHALLOW_DEPTH} deep", Write(SHALLOW_DEPTH)));
            Results.Add(CheckTooDeep($"{ShapeName} {DEEP_DEPTH} deep", Write(DEEP_DEPTH)));
        }
        return new(Results.Count, Results.OfType<FailedTestResult>().ToArray());
    }
}
