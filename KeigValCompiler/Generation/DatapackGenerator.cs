using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Main.Project;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;

namespace KeigValCompiler.Generation;

/* Builds the model of the datapack from the resolved code, as spec/runtime.md describes it, with only what the code
 * needs: Main and every function of the program's it calls, directly or not, from code which can run, each lowered
 * into the intermediate form, given the frames which keep its registers across the calls which can lead back into
 * it, and written as a function of commands of its own, followed by the functions made for its branches and loops;
 * then the runtime around them, which RuntimeWriter writes. The runtime handles the project's command limit unless
 * the compiler can show that running Main stays within it and within the game rule's default, which the compiler
 * takes as the world's limit: when no function the program runs holds a loop or makes a call which can lead back
 * into it, and the most Main's function can cost of the command quota, as if every test passed, is within both. What
 * the compiler does not turn into commands is reported, and then there is no model. That includes what C# runs
 * before a function the datapack runs: the initialization of the type holding it. */
internal sealed class DatapackGenerator
{
    // Private fields.
    private readonly PackResolutionContext _context;
    private readonly CompilerMessageCollection _messages;


    // Constructors.
    internal DatapackGenerator(PackResolutionContext context, CompilerMessageCollection messages)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
    }


    // Internal methods.
    /* The datapack's model, for a project of these settings, or null when a part of the code could not be turned
     * into commands, which has been reported. */
    internal DatapackModel? Generate(PackFunction main, ProjectSettings settings)
    {
        ArgumentNullException.ThrowIfNull(main, nameof(main));
        ArgumentNullException.ThrowIfNull(settings, nameof(settings));

        int ErrorCount = _messages.ErrorCount;
        ConstantPool Constants = new();
        MessageTextPlaces TextPlaces = new();
        List<LoweredFunction> Functions = GetCalled(new ProgramLowerer(_context, _messages, Constants, TextPlaces)
            .Lower(main));
        IEnumerable<PackMember> Holders = Functions.Select(function => MemberRelations.GetHoldingMember(
            function.Function)).OfType<PackMember>().Distinct<PackMember>(ReferenceEqualityComparer.Instance);
        foreach (PackMember Holder in Holders)
        {
            ReportTypeInitialization(Holder);
        }
        if (_messages.ErrorCount > ErrorCount)
        {
            return null;
        }

        CallGraph Calls = new(Functions);
        FrameInserter Frames = new(Calls);
        Dictionary<LoweredFunction, DatapackFunction> Written = new(ReferenceEqualityComparer.Instance);
        foreach (LoweredFunction Function in Functions)
        {
            Frames.Insert(Function);
            Written.Add(Function, new(MemberRelations.GetQualifiedDisplayName(Function.Function)));
        }

        DatapackModel Model = new();
        foreach (LoweredFunction Function in Functions)
        {
            Model.Functions.Add(Written[Function]);
            Model.Functions.AddRange(new FunctionWriter(Function, Written,
                MemberRelations.GetQualifiedDisplayName(Function.Function)).Write());
        }
        DatapackFunction MainFunction = Written[Functions[0]];
        new RuntimeWriter(settings.NameSpace, settings.CommandLimit, Constants, TextPlaces).Write(Model,
            MainFunction, IsLimitHandled(Functions, Calls, MainFunction, settings.CommandLimit));
        return Model;
    }


    // Private static methods.
    /* The functions lowered which Main, the first, calls, directly or not, from code which can run, in the order
     * they were lowered: one called only from code which never runs was lowered for what it reports alone. */
    private static List<LoweredFunction> GetCalled(IReadOnlyList<LoweredFunction> lowered)
    {
        HashSet<LoweredFunction> Called = new(ReferenceEqualityComparer.Instance) { lowered[0] };
        Stack<LoweredFunction> Pending = new();
        Pending.Push(lowered[0]);
        while (Pending.Count > 0)
        {
            foreach (LoweredFunction Callee in CallGraph.GetCallees(Pending.Pop()))
            {
                if (Called.Add(Callee))
                {
                    Pending.Push(Callee);
                }
            }
        }
        return lowered.Where(function => Called.Contains(function)).ToList();
    }

    /* Whether a field or property is static and starts with a value which is not a constant, which initializing
     * its type works out. */
    private static bool IsInitializedWithType(PackMember member, BoundExpression? initialValue)
    {
        return MemberRelations.IsStaticMember(member) && (initialValue != null)
            && (initialValue.ConstantValue == null);
    }

    /* Whether the load operation handles the command limit: unless the program is bounded, no function it runs
     * holding a loop or making a call which can lead back into it, and the most Main's function can cost of the
     * command quota, as if every test passed, is within both the project's limit and the game rule's default. */
    private static bool IsLimitHandled(IReadOnlyList<LoweredFunction> functions,
        CallGraph calls,
        DatapackFunction main,
        int commandLimit)
    {
        bool IsBounded = !functions.Any(function => HoldsLoop(function.Body)
            || CallGraph.GetCalls(function.Body).Any(call => calls.CanLeadBack(function, call)));
        long? Bound = IsBounded ? new CommandQuotaBound().GetMostCost(main) : null;
        return (Bound == null)
            || (Bound > Math.Min(commandLimit, CommandSyntax.DEFAULT_MAX_COMMAND_SEQUENCE_LENGTH));
    }

    /* Whether a block holds a loop, in the blocks its statements hold included. */
    private static bool HoldsLoop(LoweredBlock block)
    {
        return block.Statements.Any(statement => (statement is LoweredLoop) || statement.Blocks.Any(HoldsLoop));
    }


    // Private methods.
    /* What initializes a type holding a function the datapack runs, which C# runs before the first of them: its
     * static constructor, and the values its static fields and properties start with which are not constants. The
     * compiler does not turn a type's initialization into commands, so each is reported rather than dropped, but
     * for a static constructor with nothing in its body, which does nothing. */
    private void ReportTypeInitialization(PackMember holder)
    {
        IPackFunctionHolder Functions = (IPackFunctionHolder)holder;
        IEnumerable<PackMember> Constructors = Functions.Functions.Where(function => (function is PackConstructor)
            && MemberRelations.IsStaticMember(function)
            && ((function.BoundBody == null) || (function.BoundBody.Statements.Count > 0)));
        IEnumerable<PackMember> Fields = ((IPackFieldHolder)holder).Fields.Where(
            field => IsInitializedWithType(field, field.BoundInitialValue));
        IEnumerable<PackMember> Properties = Functions.Properties.Where(
            property => IsInitializedWithType(property, property.BoundInitialValue));

        string HolderName = MemberRelations.GetDisplayName(holder);
        foreach (PackMember Member in Constructors.Concat(Fields).Concat(Properties))
        {
            _messages.AddError(_context.ErrorCreator.TypeInitializationNotGenerated.CreateOptions(HolderName),
                _context.GetLocation(Member), null);
        }
    }
}
