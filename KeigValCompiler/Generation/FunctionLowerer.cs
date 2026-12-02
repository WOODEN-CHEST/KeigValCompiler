using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Pack;
using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Error;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Resolver;

namespace KeigValCompiler.Generation;

/* Turns a function's bound body into the commands of a datapack function, statement by statement. A call sending a
 * message known when compiling to the server, the audience of every player online, becomes the command spec/
 * audiences.md gives for it, with the message written into it: "tellraw @a" for SendMessage, and "title @a
 * actionbar" for SendActionBar. A "return" with no value as the function's last statement needs no command. Every
 * other statement, call and message is reported as one the compiler does not turn into commands, at its line, and
 * none is dropped. A message made of values known when compiling which no command can hold is reported as what is
 * wrong with it. */
internal sealed class FunctionLowerer
{
    // Private fields.
    private readonly PackResolutionContext _context;
    private readonly CompilerMessageCollection _messages;
    private readonly ValueEvaluator _values;


    // Constructors.
    internal FunctionLowerer(PackResolutionContext context, CompilerMessageCollection messages)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
        _values = new(context.ErrorCreator);
    }


    // Internal methods.
    /* The function's body, as commands added to the datapack function. */
    internal void Lower(PackFunction function, DatapackFunction target)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        ArgumentNullException.ThrowIfNull(target, nameof(target));

        BoundBlock Body = function.BoundBody
            ?? throw new ArgumentException($"\"{function}\" has no bound body to lower.", nameof(function));
        LowerBlock(function, Body, target, true);
    }


    // Private methods.
    /* A block's statements in order; the last statement of the function's own block may be a "return" with no
     * value. */
    private void LowerBlock(PackFunction function, BoundBlock block, DatapackFunction target, bool isFunctionBody)
    {
        for (int Index = 0; Index < block.Statements.Count; Index++)
        {
            BoundStatement Statement = block.Statements[Index];
            bool IsLast = isFunctionBody && (Index == block.Statements.Count - 1);
            switch (Statement)
            {
                case BoundReturn { Value: null } when IsLast:
                    break;

                case BoundExpressionStatement { Expression: BoundCall Call }:
                    LowerCall(function, Call, target);
                    break;

                default:
                    Report(_context.ErrorCreator.StatementNotGenerated.CreateOptions(), function, Statement.Syntax);
                    break;
            }
        }
    }

    /* A call standing as a statement: one sending a message to every player online. */
    private void LowerCall(PackFunction function, BoundCall call, DatapackFunction target)
    {
        IntrinsicOperation? Operation = call.Function.Intrinsic;
        if (Operation is not (IntrinsicOperation.SendMessage or IntrinsicOperation.SendActionBar))
        {
            Report(_context.ErrorCreator.CallNotGenerated.CreateOptions(
                MemberRelations.GetQualifiedDisplayName(call.Function)), function, call.Syntax);
            return;
        }
        if (!_values.TryGetMessage(call.Arguments[0], out TextComponentValue? Message,
            out ErrorCreateOptions? Problem))
        {
            Report(Problem ?? _context.ErrorCreator.MessageNotKnown.CreateOptions(), function, call.Syntax);
            return;
        }

        target.Commands.Add((Operation == IntrinsicOperation.SendMessage)
            ? new TellrawCommand(CommandSyntax.SELECTOR_ALL_PLAYERS, Message!)
            : new TitleActionBarCommand(CommandSyntax.SELECTOR_ALL_PLAYERS, Message!));
    }

    /* What the compiler does not turn into commands, at the line of what it is about, in the function's file. */
    private void Report(ErrorCreateOptions error, PackFunction function, Statement? where)
    {
        int Line = ((where != null) && (where.Origin.Line != CompilerMessageLocation.LINE_UNKNOWN))
            ? where.Origin.Line : function.SourceFileOrigin.Line;
        _messages.AddError(error, new CompilerMessageLocation(function.SourceFile.Path, Line,
            CompilerMessageLocation.COLUMN_UNKNOWN), null);
    }
}
