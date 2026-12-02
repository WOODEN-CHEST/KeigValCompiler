using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;

namespace KeigValCompiler.Generation;

/* Builds the model of the datapack from the resolved code, as spec/runtime.md describes it, with only what the code
 * needs: the function the datapack runs when it is loaded, Main, as a function of commands which the load tag runs.
 * What the compiler does not turn into commands is reported, and then there is no model. That includes what runs
 * before Main, as C# runs it: the initialization of the type holding it. */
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
    /* The datapack's model, or null when a part of the code could not be turned into commands, which has been
     * reported. */
    internal DatapackModel? Generate(PackFunction main)
    {
        ArgumentNullException.ThrowIfNull(main, nameof(main));

        int ErrorCount = _messages.ErrorCount;
        ReportTypeInitialization(main);
        DatapackModel Model = new();
        DatapackFunction Load = new(MemberRelations.GetQualifiedDisplayName(main));
        new FunctionLowerer(_context, _messages).Lower(main, Load);
        Model.Functions.Add(Load);
        Model.LoadFunctions.Add(Load);
        return (_messages.ErrorCount > ErrorCount) ? null : Model;
    }


    // Private static methods.
    /* Whether a field or property is static and starts with a value which is not a constant, which initializing
     * its type works out. */
    private static bool IsInitializedWithType(PackMember member, BoundExpression? initialValue)
    {
        return MemberRelations.IsStaticMember(member) && (initialValue != null)
            && (initialValue.ConstantValue == null);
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
