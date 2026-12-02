using KeigValCompiler.Error;
using KeigValCompiler.Main.Project;
using KeigValCompiler.Semantician;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Analysis;

/* Finds the function the datapack runs when it is loaded, as spec/runtime.md says: a function named Main the
 * project's code declares in a class or a structure. When the project's setting "main_class" names a class, it is
 * the one that class holds; otherwise it is the only one the project's code declares. It has to be static, take
 * no generic parameters, be held by a type which takes none, since nothing gives them type arguments, and take
 * nothing or one DataPackEntryArgs. What is wrong is reported as a project's message. When no class or structure
 * holds one, a function named Main held elsewhere, by a namespace or an interface, is reported as being there. */
internal sealed class EntryPointFinder
{
    // Private fields.
    private readonly PackResolutionContext _context;
    private readonly CompilerMessageCollection _messages;


    // Constructors.
    internal EntryPointFinder(PackResolutionContext context, CompilerMessageCollection messages)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
    }


    // Internal methods.
    /* The function the datapack runs when it is loaded, or null when there is none which can be, which has been
     * reported. */
    internal PackFunction? Find(ProjectSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings, nameof(settings));

        ErrorRepository ErrorCreator = _context.ErrorCreator;
        List<PackFunction> Candidates;
        if (settings.MainClass != null)
        {
            PackMember? Holder = GetUserTypes().FirstOrDefault(
                type => type.SelfIdentifier.ResolvedName == settings.MainClass);
            if (Holder == null)
            {
                _messages.AddError(ErrorCreator.MainClassNotFound.CreateOptions(ProjectFileSyntax.KEY_MAIN_CLASS,
                    settings.MainClassSource!, settings.MainClass), settings.MainClassLocation, null);
                return null;
            }
            Candidates = GetMainFunctions(Holder).ToList();
            if (Candidates.Count == 0)
            {
                _messages.AddError(ErrorCreator.MainClassWithoutMain.CreateOptions(ProjectFileSyntax.KEY_MAIN_CLASS,
                    settings.MainClassSource!, settings.MainClass), _context.GetLocation(Holder), null);
                return null;
            }
            if (Candidates.Count > 1)
            {
                _messages.AddError(ErrorCreator.MainClassWithSeveralMain.CreateOptions(
                    ProjectFileSyntax.KEY_MAIN_CLASS, settings.MainClassSource!, settings.MainClass,
                    DescribeAll(Candidates)), _context.GetLocation(Holder), null);
                return null;
            }
        }
        else
        {
            Candidates = GetUserTypes().SelectMany(type => GetMainFunctions(type)).ToList();
            if (Candidates.Count == 0)
            {
                ReportNoneInType();
                return null;
            }
            if (Candidates.Count > 1)
            {
                _messages.AddError(ErrorCreator.EntryPointSeveral.CreateOptions(DescribeAll(Candidates),
                    ProjectFileSyntax.KEY_MAIN_CLASS), CompilerMessageLocation.None, null);
                return null;
            }
        }

        PackFunction Main = Candidates[0];
        if (!IsEntryPoint(Main))
        {
            _messages.AddError(ErrorCreator.EntryPointWrongSignature.CreateOptions(
                MemberRelations.GetQualifiedDisplayName(Main), LibraryTypes.DataPackEntryArgs.FullName),
                _context.GetLocation(Main), null);
            return null;
        }
        return Main;
    }


    // Private static methods.
    /* The functions named Main a type declares itself. */
    private static IEnumerable<PackFunction> GetMainFunctions(PackMember type)
    {
        return ((IPackFunctionHolder)type).Functions.Where(IsNamedMain);
    }

    /* Whether a function is one named Main: not a constructor, an operator, an accessor or an explicit
     * implementation. */
    private static bool IsNamedMain(PackFunction function)
    {
        return (function is not PackConstructor)
            && (function.SelfIdentifier.SourceCodeName == KGVL.ENTRY_POINT_NAME)
            && !MemberRelations.IsAccessor(function) && (MemberRelations.GetOperatorOverload(function) == null)
            && (MemberRelations.GetExplicitInterface(function) == null);
    }


    // Private methods.
    /* The classes and structures the project's code declares, in the order of its files. */
    private IEnumerable<PackMember> GetUserTypes()
    {
        return _context.Pack.Types.Where(type => (type.SourceFile.Kind == SourceFileKind.User)
            && (type is PackClass or PackStruct));
    }

    /* No class or structure of the project's code holds a function named Main: each one held elsewhere, by a
     * namespace or an interface, is reported where it is, or the lack of any when there is none. */
    private void ReportNoneInType()
    {
        List<PackFunction> Elsewhere = _context.Pack.Functions.Where(function => IsNamedMain(function)
            && (function.SourceFile.Kind == SourceFileKind.User)
            && (MemberRelations.GetHoldingMember(function) is null or PackInterface)).ToList();
        foreach (PackFunction Function in Elsewhere)
        {
            _messages.AddError(_context.ErrorCreator.EntryPointOutsideType.CreateOptions(
                MemberRelations.GetHolderKindName(Function), MemberRelations.GetHolderDisplayName(Function)),
                _context.GetLocation(Function), null);
        }
        if (Elsewhere.Count == 0)
        {
            _messages.AddError(_context.ErrorCreator.EntryPointNotFound.CreateOptions(
                LibraryTypes.DataPackEntryArgs.FullName), CompilerMessageLocation.None, null);
        }
    }

    /* Functions named Main as messages list them, each as Describe writes it. */
    private string DescribeAll(IEnumerable<PackFunction> functions)
    {
        return string.Join(KGVL.COMMA + " ", functions.Select(function => $"\"{Describe(function)}\""));
    }

    /* A function named Main held by a type, as messages name it among others: after the full name of its type,
     * which the setting "main_class" takes, and with its parameters, each written as its type after how it is
     * passed, so that no two are written alike. */
    private string Describe(PackFunction function)
    {
        string Parameters = string.Join(KGVL.COMMA + " ", function.Parameters.Select(DescribeParameter));
        return MemberRelations.GetHoldingMember(function)!.SelfIdentifier.ResolvedName + KGVL.MEMBER_ACCESS
            + function.SelfIdentifier.SourceCodeName + KGVL.OPEN_PARENTHESIS + Parameters + KGVL.CLOSE_PARENTHESIS;
    }

    /* A parameter as messages name it among a function's: its type, after "ref", "out", "in" or "params" when it
     * is written with one. */
    private string DescribeParameter(FunctionParameter parameter)
    {
        string? Keyword = parameter.Modifiers switch
        {
            FunctionParameterModifier.Ref => KGVL.KEYWORD_REF,
            FunctionParameterModifier.Out => KGVL.KEYWORD_OUT,
            FunctionParameterModifier.In => KGVL.KEYWORD_IN,
            FunctionParameterModifier.Params => KGVL.KEYWORD_PARAMS,
            _ => null
        };
        string Type = _context.TypeReader.Read(parameter.Type!)?.ToString() ?? string.Empty;
        return (Keyword == null) ? Type : Keyword + " " + Type;
    }

    /* Whether a function can be what the datapack runs: static, with no generic parameters of its own or of a
     * type around it, and taking nothing or one DataPackEntryArgs, by value. */
    private bool IsEntryPoint(PackFunction function)
    {
        if (!MemberRelations.IsStaticMember(function) || (function.GenericParameters.Count > 0))
        {
            return false;
        }
        for (PackMember? Type = MemberRelations.GetHoldingMember(function); Type != null;
            Type = MemberRelations.GetHoldingMember(Type))
        {
            if ((Type is IGenericParameterHolder Holder) && (Holder.GenericParameters.Count > 0))
            {
                return false;
            }
        }

        List<FunctionParameter> Parameters = function.Parameters.ToList();
        if (Parameters.Count == 0)
        {
            return true;
        }
        PackMember? EntryArgs = _context.Registry.GetDeclaredType(LibraryTypes.DataPackEntryArgs);
        return (Parameters.Count == 1) && (Parameters[0].Modifiers == FunctionParameterModifier.None)
            && (EntryArgs != null) && (_context.TypeReader.Read(Parameters[0].Type!) is DeclaredType ParameterType)
            && ReferenceEquals(ParameterType.Declaration, EntryArgs);
    }
}
