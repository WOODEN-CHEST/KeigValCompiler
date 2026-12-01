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
 * nothing or one DataPackEntryArgs. What is wrong is reported as a project's message. */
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
                    settings.MainClassSource!, settings.MainClass), CompilerMessageLocation.None, null);
                return null;
            }
            Candidates = GetMainFunctions(Holder).ToList();
            if (Candidates.Count == 0)
            {
                _messages.AddError(ErrorCreator.MainClassWithoutMain.CreateOptions(ProjectFileSyntax.KEY_MAIN_CLASS,
                    settings.MainClassSource!, settings.MainClass), _context.GetLocation(Holder), null);
                return null;
            }
        }
        else
        {
            Candidates = GetUserTypes().SelectMany(type => GetMainFunctions(type)).ToList();
            if (Candidates.Count == 0)
            {
                _messages.AddError(ErrorCreator.EntryPointNotFound.CreateOptions(
                    LibraryTypes.DataPackEntryArgs.FullName), CompilerMessageLocation.None, null);
                return null;
            }
        }

        if (Candidates.Count > 1)
        {
            string Names = string.Join(", ", Candidates.Select(
                function => $"\"{MemberRelations.GetQualifiedDisplayName(function)}\""));
            _messages.AddError(ErrorCreator.EntryPointSeveral.CreateOptions(Names, ProjectFileSyntax.KEY_MAIN_CLASS),
                CompilerMessageLocation.None, null);
            return null;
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


    // Private methods.
    /* The classes and structures the project's code declares, in the order of its files. */
    private IEnumerable<PackMember> GetUserTypes()
    {
        return _context.Pack.Types.Where(type => (type.SourceFile.Kind == SourceFileKind.User)
            && (type is PackClass or PackStruct));
    }

    /* The functions named Main a type declares itself: not a constructor, an operator, an accessor or an explicit
     * implementation. */
    private static IEnumerable<PackFunction> GetMainFunctions(PackMember type)
    {
        return ((IPackFunctionHolder)type).Functions.Where(function => (function is not PackConstructor)
            && (function.SelfIdentifier.SourceCodeName == KGVL.ENTRY_POINT_NAME)
            && !MemberRelations.IsAccessor(function) && (MemberRelations.GetOperatorOverload(function) == null)
            && (MemberRelations.GetExplicitInterface(function) == null));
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
