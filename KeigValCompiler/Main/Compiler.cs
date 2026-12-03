using KeigValCompiler.Analysis;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Error;
using KeigValCompiler.Generation;
using KeigValCompiler.Main.Commandline;
using KeigValCompiler.Main.Project;
using KeigValCompiler.Semantician;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;
using KeigValCompiler.Source;
using KeigValCompiler.Source.Parser;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace KeigValCompiler.Main;

public static class Compiler
{
    // Internal static fields.
    internal static Version CompilerVersion { get; } = new Version(1, 0, 0, 0);

    /* Process exit codes. */
    internal const int EXIT_CODE_SUCCESS = 0;
    internal const int EXIT_CODE_FAILURE = 1;


    // Private static fields.
    /* The stack the stages run on, whatever a system gives its main thread, which can be as little as 1 MB.
     * Every stage walks the parse tree by recursion; nesting is limited to 512 levels, which cost the parser up
     * to about 2 MB in a Debug build, and this leaves room for each later stage. */
    private const int COMPILER_STACK_SIZE = 64 * 1024 * 1024;


    // Internal static methods.
    internal static int Main(string[] args)
    {
        ErrorRepository ErrorCreator = new();
        CompilerArguments Arguments = new();
        CompilerMessageCollection CommandlineMessages = new();

        CommandlineParser ArgumentParser = new(Arguments.Repository, new CommandlineParsingContext()
        {
            ErrorCreator = ErrorCreator,
            Messages = CommandlineMessages
        });
        CommandlineParseResult ParseResult = ArgumentParser.Parse(args);

        /* Help is printed even over mistakes elsewhere on the command line, since it is what explains them. */
        if ((args.Length == 0) || ParseResult.IsPresent(Arguments.Help))
        {
            PrintHelp(Arguments);
            return EXIT_CODE_SUCCESS;
        }

        CompilerMessagePrinter MessagePrinter = new();
        MessagePrinter.PrintMessages(CommandlineMessages);
        MessagePrinter.PrintSummary(CommandlineMessages);
        if (CommandlineMessages.HasErrors)
        {
            Console.WriteLine($"Run the compiler with \"{Arguments.Help.DisplayName}\" to list every argument "
                + "it accepts.");
            return EXIT_CODE_FAILURE;
        }

        CompilerOptions Options = new(ParseResult, Arguments);

        try
        {
            Console.WriteLine($"Compiling pack using KeigVal compiler {CompilerVersion}.");
            Stopwatch CompilationTimeMeasurer = new();
            CompilationTimeMeasurer.Start();

            bool IsCompilationSuccessful = CompilePack(Options, Arguments, ErrorCreator, PrintStageMessages);

            CompilationTimeMeasurer.Stop();
            if (!IsCompilationSuccessful)
            {
                Console.WriteLine($"Failed to compile the datapack after {CompilationTimeMeasurer.Elapsed}");
                return EXIT_CODE_FAILURE;
            }

            Console.WriteLine(Options.IsParseOnly
                ? $"Successfully parsed the pack in {CompilationTimeMeasurer.Elapsed}"
                : (Options.IsCheckOnly ? $"Successfully checked the pack in {CompilationTimeMeasurer.Elapsed}"
                    : $"Successfully compiled the datapack in {CompilationTimeMeasurer.Elapsed}"));
            return EXIT_CODE_SUCCESS;
        }
        catch (Exception e) when (e is PackContentException or SourceFileReadException)
        {
            Console.WriteLine(e.Message);
            return EXIT_CODE_FAILURE;
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return EXIT_CODE_FAILURE;
        }
    }

    /* Every stage reports everything it found before the next one is allowed to start. Running a
     * stage on what a failed one left behind only buries its errors under invented ones. Each stage's
     * messages are handed on as soon as it is done, to be printed, or kept by the tests. The stages run
     * on a stack of COMPILER_STACK_SIZE: the project's settings, unless the run stops after parsing or
     * checking, which need none; parsing; resolution; and the datapack's generation. */
    internal static bool CompilePack(CompilerOptions options,
        CompilerArguments arguments,
        ErrorRepository errorCreator,
        Action<CompilerMessageCollection> reportStage)
    {
        ArgumentNullException.ThrowIfNull(options, nameof(options));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));
        ArgumentNullException.ThrowIfNull(errorCreator, nameof(errorCreator));
        ArgumentNullException.ThrowIfNull(reportStage, nameof(reportStage));

        return RunOnCompilerStack(() => RunStages(options, arguments, errorCreator, reportStage));
    }

    /* Everything the resolution stage shares between its passes, for a pack which has been parsed, with whether the
     * user's integer arithmetic is checked by default. */
    internal static PackResolutionContext CreateResolutionContext(DataPack pack,
        ErrorRepository errorCreator,
        CompilerMessageCollection messages,
        bool isCheckedArithmetic)
    {
        ArgumentNullException.ThrowIfNull(pack, nameof(pack));
        ArgumentNullException.ThrowIfNull(errorCreator, nameof(errorCreator));
        ArgumentNullException.ThrowIfNull(messages, nameof(messages));

        BuiltInTypeRegistry Registry = new();
        SemanticTypeReader TypeReader = new(Registry);
        GenericConstraintReader Constraints = new(TypeReader);
        return new()
        {
            Pack = pack,
            Registry = Registry,
            TypeSearcher = new(pack),
            TypeReader = TypeReader,
            Constraints = Constraints,
            Hierarchy = new(TypeReader, Constraints, Registry),
            SignatureReader = new(TypeReader),
            BindingTable = DefaultLibraryBindings.CreateTable(),
            IdentifierGenerator = new(),
            ErrorCreator = errorCreator,
            Messages = messages,
            IsCheckedArithmetic = isCheckedArithmetic
        };
    }


    // Private static methods.
    /* What CompilePack does, on the stack it runs it on. */
    private static bool RunStages(CompilerOptions options,
        CompilerArguments arguments,
        ErrorRepository errorCreator,
        Action<CompilerMessageCollection> reportStage)
    {
        ProjectSettings? Settings = null;
        if (options.IsGenerating)
        {
            CompilerMessageCollection SettingMessages = new();
            Settings = new ProjectSettingsReader(errorCreator, SettingMessages).Read(options.ProjectDirectory,
                options.SettingArguments, arguments.GetSettingNames());
            reportStage(SettingMessages);
            if ((Settings == null) || SettingMessages.HasErrors)
            {
                return false;
            }
        }

        CompilerMessageCollection Messages = new();
        ParserUtilities ParserUtilities = new();
        DataPack Pack = new();

        PackParser Parser = new(errorCreator, ParserUtilities, Messages);
        ParseLibrary(Parser, Pack, options, arguments, errorCreator, Messages);
        Parser.ParseDirectory(Pack, options.ProjectDirectory, SourceFileKind.User);

        reportStage(Messages);
        if (Messages.HasErrors || options.IsParseOnly)
        {
            return !Messages.HasErrors;
        }

        /* A run stopping after checking reads no settings, and arithmetic is then unchecked by default. */
        PackResolutionContext Context = ResolvePack(Pack, options, arguments, errorCreator,
            Settings?.IsCheckedArithmetic ?? false);
        reportStage(Context.Messages);
        if (Context.Messages.HasErrors || !options.IsGenerating)
        {
            return !Context.Messages.HasErrors;
        }
        return GenerateDataPack(Context, Settings!, options.LibraryDirectory, reportStage);
    }

    /* The datapack, from the resolved pack: the function it runs when it is loaded, found first, then the code
     * it needs, turned into the game's commands, and the datapack's files, written once nothing reported an
     * error, never over the directories the code was read from. */
    private static bool GenerateDataPack(PackResolutionContext context,
        ProjectSettings settings,
        string libraryDirectory,
        Action<CompilerMessageCollection> reportStage)
    {
        CompilerMessageCollection Messages = new();
        PackFunction? Main = new EntryPointFinder(context, Messages).Find(settings);
        DatapackModel? Model = (Main == null) ? null : new DatapackGenerator(context, Messages).Generate(Main,
            settings);
        bool IsWritten = (Model != null) && new DatapackWriter(context.ErrorCreator, Messages).Write(Model,
            settings.DataPackDirectory, settings.Description, settings.NameSpace, CompilerVersion,
            new[] { settings.ProjectDirectory, libraryDirectory });
        reportStage(Messages);
        return IsWritten;
    }

    /* Runs the work on a thread of its own with a stack of COMPILER_STACK_SIZE and waits for it. An exception
     * thrown there is thrown here again, as it was, so that callers see no difference. */
    private static T RunOnCompilerStack<T>(Func<T> work)
    {
        T? Result = default;
        ExceptionDispatchInfo? Failure = null;
        Thread Worker = new(() =>
        {
            try
            {
                Result = work();
            }
            catch (Exception e)
            {
                Failure = ExceptionDispatchInfo.Capture(e);
            }
        }, COMPILER_STACK_SIZE);

        Worker.Start();
        Worker.Join();
        Failure?.Throw();
        return Result!;
    }

    private static void PrintStageMessages(CompilerMessageCollection messages)
    {
        CompilerMessagePrinter MessagePrinter = new();
        MessagePrinter.PrintMessages(messages);
        MessagePrinter.PrintSummary(messages);
    }

    /* Its messages are a collection of their own, the context's, so that the parser's warnings are not printed
     * again with them. As with parsing, a broken library says so once, on top of its own errors. */
    private static PackResolutionContext ResolvePack(DataPack pack,
        CompilerOptions options,
        CompilerArguments arguments,
        ErrorRepository errorCreator,
        bool isCheckedArithmetic)
    {
        CompilerMessageCollection Messages = new();
        PackResolutionContext Context = CreateResolutionContext(pack, errorCreator, Messages, isCheckedArithmetic);

        new FullPackResolver().ResolvePack(Context);

        if (Context.HasLibraryErrors())
        {
            Messages.AddError(errorCreator.LibraryHasErrors.CreateOptions(options.LibraryDirectory,
                arguments.Library.DisplayName), new CompilerMessageLocation(options.LibraryDirectory), null);
        }
        return Context;
    }

    /* The standard library is read into the same pack as the user's code, and before it, since what
     * the user's code names is looked for there too. A broken library is not the user's fault, which
     * one error of its own says. The user's code is still read afterwards, because its parse errors
     * do not depend on the library. */
    private static void ParseLibrary(PackParser parser,
        DataPack pack,
        CompilerOptions options,
        CompilerArguments arguments,
        ErrorRepository errorCreator,
        CompilerMessageCollection messages)
    {
        if (!Directory.Exists(options.LibraryDirectory))
        {
            messages.AddError(errorCreator.LibraryDirectoryNotFound.CreateOptions(options.LibraryDirectory,
                arguments.Library.DisplayName), CompilerMessageLocation.None, null);
            return;
        }

        int ErrorCountBeforeLibrary = messages.ErrorCount;
        parser.ParseDirectory(pack, options.LibraryDirectory, SourceFileKind.Library);

        if (messages.ErrorCount > ErrorCountBeforeLibrary)
        {
            messages.AddError(errorCreator.LibraryHasErrors.CreateOptions(options.LibraryDirectory,
                arguments.Library.DisplayName), new CompilerMessageLocation(options.LibraryDirectory), null);
        }
    }

    private static void PrintHelp(CompilerArguments arguments)
    {
        Console.WriteLine($"KeigVal Compiler Version {CompilerVersion}.");
        Console.WriteLine();

        CommandlineHelpPrinter HelpPrinter = new();
        HelpPrinter.PrintHelp(AppDomain.CurrentDomain.FriendlyName, arguments.Repository);
    }
}