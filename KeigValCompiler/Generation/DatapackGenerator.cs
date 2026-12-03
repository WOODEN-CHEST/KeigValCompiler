using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;

namespace KeigValCompiler.Generation;

/* Builds the model of the datapack from the resolved code, as spec/runtime.md describes it, with only what the code
 * needs: Main, lowered into the intermediate form and written as a function of commands, which the load tag runs.
 * When its commands use registers, the load tag runs a start function before it and an end function after it, each
 * a top-level execution of its own: the start function makes the objective of every register, removing it first,
 * since one which a run left behind when it did not end keeps its scores, and sets the constants the functions
 * read; the end function removes every objective. What the compiler does not turn into commands is reported, and
 * then there is no model. That includes what runs before Main, as C# runs it: the initialization of the type
 * holding it. */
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
        ReportTypeInitialization(main);
        ConstantPool Constants = new();
        LoweredFunction Lowered = new FunctionLowerer(_context, _messages, Constants, main).Lower();
        if (_messages.ErrorCount > ErrorCount)
        {
            return null;
        }

        DatapackModel Model = new();
        DatapackFunction Load = new(MemberRelations.GetQualifiedDisplayName(main));
        CommandEmitter.Emit(Lowered, Load);
        Model.Functions.Add(Load);
        AddLoadFunctions(Model, Load, Constants);
        return Model;
    }


    // Private static methods.
    /* Whether a field or property is static and starts with a value which is not a constant, which initializing
     * its type works out. */
    private static bool IsInitializedWithType(PackMember member, BoundExpression? initialValue)
    {
        return MemberRelations.IsStaticMember(member) && (initialValue != null)
            && (initialValue.ConstantValue == null);
    }

    /* The functions the load tag runs, in order: Main's alone when no command uses a register, and otherwise the
     * start function, Main's and the end function, which the model holds in that order too. */
    private static void AddLoadFunctions(DatapackModel model, DatapackFunction main, ConstantPool constants)
    {
        DatapackUses Uses = new(model);
        if (Uses.StorageRoots.Count > 0)
        {
            throw new NotImplementedException("The datapack's commands keep data in its storage, which the end of "
                + "the load operation does not remove.");
        }
        if (Uses.Registers.Count == 0)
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
        model.Functions.Insert(0, Start);
        model.Functions.Add(End);
        model.LoadFunctions.AddRange(new[] { Start, main, End });
    }


    // Private methods.
    /* What initializes the type holding Main, which C# runs before Main: its static constructor, and the values its
     * static fields and properties start with which are not constants. The compiler does not turn a type's
     * initialization into commands, so each is reported rather than dropped, but for a static constructor with
     * nothing in its body, which does nothing. */
    private void ReportTypeInitialization(PackFunction main)
    {
        PackMember Holder = MemberRelations.GetHoldingMember(main)!;
        IPackFunctionHolder Functions = (IPackFunctionHolder)Holder;
        IEnumerable<PackMember> Constructors = Functions.Functions.Where(function => (function is PackConstructor)
            && MemberRelations.IsStaticMember(function)
            && ((function.BoundBody == null) || (function.BoundBody.Statements.Count > 0)));
        IEnumerable<PackMember> Fields = ((IPackFieldHolder)Holder).Fields.Where(
            field => IsInitializedWithType(field, field.BoundInitialValue));
        IEnumerable<PackMember> Properties = Functions.Properties.Where(
            property => IsInitializedWithType(property, property.BoundInitialValue));

        string HolderName = MemberRelations.GetDisplayName(Holder);
        foreach (PackMember Member in Constructors.Concat(Fields).Concat(Properties))
        {
            _messages.AddError(_context.ErrorCreator.TypeInitializationNotGenerated.CreateOptions(HolderName),
                _context.GetLocation(Member), null);
        }
    }
}
