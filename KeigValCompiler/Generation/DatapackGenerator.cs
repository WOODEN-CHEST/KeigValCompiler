using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;

namespace KeigValCompiler.Generation;

/* Builds the model of the datapack from the resolved code, as spec/runtime.md describes it, with only what the code
 * needs: the function the datapack runs when it is loaded, Main, as a function of commands which the load tag runs.
 * What the compiler does not turn into commands is reported, and then there is no model. */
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
        DatapackModel Model = new();
        DatapackFunction Load = new(MemberRelations.GetQualifiedDisplayName(main));
        new FunctionLowerer(_context, _messages).Lower(main, Load);
        Model.Functions.Add(Load);
        Model.LoadFunctions.Add(Load);
        return (_messages.ErrorCount > ErrorCount) ? null : Model;
    }
}
