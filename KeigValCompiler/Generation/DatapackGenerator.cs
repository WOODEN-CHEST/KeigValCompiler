using KeigValCompiler.Datapack;
using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;

namespace KeigValCompiler.Generation;

/* Builds the model of the datapack from the resolved code, as spec/runtime.md describes it, with only what the code
 * needs: Main and every function of the program's it calls, directly or not, from code which can run, each lowered
 * into the intermediate form, given the frames which keep its registers across the calls which can lead back into
 * it, and written as a function of commands of its own, followed by the functions made for its branches and loops;
 * the load tag runs Main's. When the commands use registers or the main storage, the
 * load tag runs a start function before it and an end function after it, each a top-level execution of its own: the
 * start function makes the objective of every register, removing it first, since one which a run left behind when
 * it did not end keeps its scores, sets the constants the functions read, and empties the stack, which such a run
 * can leave frames on; the end function removes every objective, the stack, and the places messages put bools into
 * as their text, which a message always sets before it reads them. What the compiler does not turn into commands is
 * reported, and then there is no model. That includes what C# runs before a function the datapack runs: the
 * initialization of the type holding it. */
internal sealed class DatapackGenerator
{
    // Static fields.
    /* What the load operation's start and end functions are made from, as messages name them. */
    private const string START_ORIGIN = "the start of the load operation";
    private const string END_ORIGIN = "the end of the load operation";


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
    /* The datapack's model, or null when a part of the code could not be turned into commands, which has been
     * reported. */
    internal DatapackModel? Generate(PackFunction main)
    {
        ArgumentNullException.ThrowIfNull(main, nameof(main));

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

        FrameInserter Frames = new(new CallGraph(Functions));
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
        AddLoadFunctions(Model, Written[Functions[0]], Constants, TextPlaces);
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

    /* The functions the load tag runs, in order: Main's alone when no command uses a register or the main storage,
     * and otherwise the start function, Main's and the end function, which the model holds first and last. */
    private static void AddLoadFunctions(DatapackModel model,
        DatapackFunction main,
        ConstantPool constants,
        MessageTextPlaces textPlaces)
    {
        DatapackUses Uses = new(model);
        StoragePlace Stack = new(StorageKey.CreateFixed(DatapackSyntax.STACK_KEY));
        if (Uses.StorageRoots.Any(root => !root.Equals(Stack.Root) && !root.Equals(textPlaces.Root)))
        {
            throw new NotImplementedException("The datapack's commands keep data in its storage outside the stack "
                + "and the compound of messages' texts, which the load operation's start and end functions do not "
                + "prepare and remove.");
        }
        if ((Uses.Registers.Count == 0) && (Uses.StorageRoots.Count == 0))
        {
            model.LoadFunctions.Add(main);
            return;
        }

        DatapackFunction Start = new(START_ORIGIN);
        DatapackFunction End = new(END_ORIGIN);
        foreach (Register Used in Uses.Registers)
        {
            Start.Commands.Add(new ObjectiveRemoveCommand(Used));
            Start.Commands.Add(new ObjectiveAddCommand(Used));
            End.Commands.Add(new ObjectiveRemoveCommand(Used));
        }
        foreach ((int Value, Register Holder) in constants.Constants)
        {
            Start.Commands.Add(new ScoreChangeCommand(ScoreChange.Set, Holder, Value));
        }
        foreach (StorageKey Root in Uses.StorageRoots)
        {
            StoragePlace Place = new(Root);
            if (Root.Equals(Stack.Root))
            {
                Start.Commands.Add(new DataModifyValueCommand(Stack, DataModification.Set, new NbtList()));
            }
            End.Commands.Add(new DataRemoveCommand(Place));
        }
        model.Functions.Insert(0, Start);
        model.Functions.Add(End);
        model.LoadFunctions.AddRange(new[] { Start, main, End });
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
