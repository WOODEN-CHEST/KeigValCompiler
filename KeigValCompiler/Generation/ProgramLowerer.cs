using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Semantician;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Generation;

/* Lowers into the intermediate form the functions the datapack runs: Main, and every static function of the
 * program's code it calls, directly or not, each once. A function is lowered when a call to it is first met, before
 * the function making the call goes on, so that when a call asks whether the functions its later arguments call can
 * lead to the function it calls, which decides where its arguments are worked out, each of them has been lowered,
 * or is being lowered.
 *
 * The calls followed are those the compiler turns into commands: to a static function of the program's code with a
 * body, whose parameters are each passed by value, of a type a score holds, int or bool, and which returns nothing
 * or a value of such a type. Any other call is one the compiler does not turn into commands, reported where it is
 * written: to an instance function or a function of the standard library, but for the calls sending a message,
 * which the statement lowering knows; to a function with a parameter written with "ref", "out", "in" or "params";
 * and to one with a parameter or a value of a type no score holds. */
internal sealed class ProgramLowerer
{
    // Private fields.
    private readonly PackResolutionContext _context;
    private readonly CompilerMessageCollection _messages;
    private readonly ConstantPool _constants;
    private readonly MessageTextPlaces _textPlaces;

    /* Each function lowered or being lowered, by the function it is made from, and all of them in the order they
     * were first met. */
    private readonly Dictionary<PackFunction, LoweredFunction> _lowered = new(ReferenceEqualityComparer.Instance);
    private readonly List<LoweredFunction> _functions = new();

    /* The functions being lowered, each of which is calling the next one met, directly or not. */
    private readonly HashSet<LoweredFunction> _beingLowered = new(ReferenceEqualityComparer.Instance);


    // Constructors.
    internal ProgramLowerer(PackResolutionContext context,
        CompilerMessageCollection messages,
        ConstantPool constants,
        MessageTextPlaces textPlaces)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
        _constants = constants ?? throw new ArgumentNullException(nameof(constants));
        _textPlaces = textPlaces ?? throw new ArgumentNullException(nameof(textPlaces));
    }


    // Internal methods.
    /* Main and every function it calls, directly or not, lowered, Main's first, then the others in the order they
     * are first called. */
    internal IReadOnlyList<LoweredFunction> Lower(PackFunction main)
    {
        ArgumentNullException.ThrowIfNull(main, nameof(main));
        Require(main);
        return _functions;
    }

    /* The function a call calls, lowered, or a NotLoweredException for a call the compiler does not turn into
     * commands. */
    internal LoweredFunction GetCallee(BoundCall call)
    {
        ArgumentNullException.ThrowIfNull(call, nameof(call));
        ErrorCreateOptions? Problem = FindProblem(call);
        if (Problem != null)
        {
            throw new NotLoweredException(Problem.Value, call.Syntax);
        }
        return Require(call.Function);
    }

    /* The function a call calls, lowered, or null for a call the compiler does not turn into commands. */
    internal LoweredFunction? FindCallee(BoundCall call)
    {
        ArgumentNullException.ThrowIfNull(call, nameof(call));
        return (FindProblem(call) == null) ? Require(call.Function) : null;
    }

    /* Whether calling a function can lead to a call of the function which the innermost function being lowered is
     * calling, which asks: whether the function is that one, or it or a function it calls, directly or not, is
     * still being lowered, as each of those leads to the innermost one, which calls it. Every function a lowered
     * function calls has been lowered or is being lowered, so that the calls followed are all there are. */
    internal bool CanLeadTo(LoweredFunction from, LoweredFunction callee)
    {
        ArgumentNullException.ThrowIfNull(from, nameof(from));
        ArgumentNullException.ThrowIfNull(callee, nameof(callee));

        HashSet<LoweredFunction> Seen = new(ReferenceEqualityComparer.Instance);
        Stack<LoweredFunction> Pending = new();
        Pending.Push(from);
        while (Pending.Count > 0)
        {
            LoweredFunction Function = Pending.Pop();
            if (ReferenceEquals(Function, callee) || _beingLowered.Contains(Function))
            {
                return true;
            }
            if (Seen.Add(Function))
            {
                foreach (LoweredFunction Called in CallGraph.GetCallees(Function))
                {
                    Pending.Push(Called);
                }
            }
        }
        return false;
    }


    // Private static methods.
    /* The keyword a parameter is written with, which makes it passed otherwise than by value. */
    private static string GetKeyword(FunctionParameterModifier modifiers)
    {
        return modifiers switch
        {
            FunctionParameterModifier.Ref => KGVL.KEYWORD_REF,
            FunctionParameterModifier.Out => KGVL.KEYWORD_OUT,
            FunctionParameterModifier.In => KGVL.KEYWORD_IN,
            FunctionParameterModifier.Params => KGVL.KEYWORD_PARAMS,
            _ => throw new ArgumentException($"{modifiers} is not how one parameter is written.", nameof(modifiers))
        };
    }


    // Private methods.
    /* A function lowered, which is lowered now when it is met for the first time. */
    private LoweredFunction Require(PackFunction function)
    {
        if (_lowered.TryGetValue(function, out LoweredFunction? Found))
        {
            return Found;
        }

        FunctionLowerer Lowerer = new(_context, _messages, _constants, _textPlaces, this, function);
        _lowered.Add(function, Lowerer.Lowered);
        _functions.Add(Lowerer.Lowered);
        _beingLowered.Add(Lowerer.Lowered);
        Lowerer.Lower();
        _beingLowered.Remove(Lowerer.Lowered);
        return Lowerer.Lowered;
    }

    /* Why the compiler does not turn a call into commands, or null when it does. */
    private ErrorCreateOptions? FindProblem(BoundCall call)
    {
        PackFunction Function = call.Function;
        ErrorRepository ErrorCreator = _context.ErrorCreator;
        string Name = MemberRelations.GetQualifiedDisplayName(Function);
        if ((Function.SourceFile.Kind != SourceFileKind.User) || (call.Receiver != null)
            || !MemberRelations.IsStaticMember(Function) || (Function.BoundBody == null))
        {
            return ErrorCreator.CallNotGenerated.CreateOptions(Name);
        }

        foreach (FunctionParameter Parameter in Function.Parameters)
        {
            if (Parameter.Modifiers != FunctionParameterModifier.None)
            {
                return ErrorCreator.ParameterPassingNotGenerated.CreateOptions(Name,
                    Parameter.SelfIdentifier.SourceCodeName, GetKeyword(Parameter.Modifiers));
            }
        }
        foreach (FunctionParameter Parameter in Function.Parameters)
        {
            SemanticType? Type = _context.TypeReader.Read(Parameter.Type!);
            if (!FunctionRegisters.IsKeptInScore(Type))
            {
                return ErrorCreator.ParameterTypeNotGenerated.CreateOptions(Name,
                    Parameter.SelfIdentifier.SourceCodeName, Type?.ToString() ?? string.Empty);
            }
        }
        if (Function.ReturnType != null)
        {
            SemanticType? Type = _context.TypeReader.Read(Function.ReturnType);
            if (!FunctionRegisters.IsKeptInScore(Type))
            {
                return ErrorCreator.ReturnTypeNotGenerated.CreateOptions(Name, Type?.ToString() ?? string.Empty);
            }
        }
        return null;
    }
}
