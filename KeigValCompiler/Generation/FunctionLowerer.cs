using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Resolver;

namespace KeigValCompiler.Generation;

/* Lowers a function's bound body into the intermediate form, statement by statement, over registers of the
 * function's own: one for each parameter passed by value and each local of a type a score holds, int or bool, and
 * temporaries, which each statement takes as it needs them and frees when it is lowered. A block written inside the
 * body is lowered with the rest, as its locals have registers of their own. A local's declaration gives it its
 * starting value, and a constant's needs nothing, as each use of a constant is its value; an assignment, a
 * compound assignment, "++" and "--" standing as statements, and a call to a function of the program's are lowered
 * by the ValueLowerer. A call sending a message known when compiling to the server, the audience of every player
 * online, is a message sent, as spec/audiences.md gives it. A "return" as the function's last statement, or the
 * last of a block which is, leaves the function: with no value it needs nothing, and a value is worked out and
 * given to the caller. A function returning a value has to end with a "return" giving one.
 *
 * Every other statement, call and value is reported as one the compiler does not turn into commands, at the line of
 * what it is about, and none is dropped: the first such part of a statement gives up the statement. A message made
 * of values known when compiling which no command can hold is reported as what is wrong with it. */
internal sealed class FunctionLowerer
{
    // Internal fields.
    /* The function in the intermediate form, its parameters' registers there from the start, and its body filled in
     * by Lower. */
    internal LoweredFunction Lowered { get; private init; }


    // Private fields.
    private readonly PackResolutionContext _context;
    private readonly CompilerMessageCollection _messages;
    private readonly PackFunction _function;
    private readonly FunctionRegisters _registers;
    private readonly ValueLowerer _valueLowerer;
    private readonly ValueEvaluator _values;


    // Constructors.
    /* A function's lowering, which lowers the functions its calls call through the program's lowering. */
    internal FunctionLowerer(PackResolutionContext context,
        CompilerMessageCollection messages,
        ConstantPool constants,
        ProgramLowerer program,
        PackFunction function)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
        ArgumentNullException.ThrowIfNull(constants, nameof(constants));
        ArgumentNullException.ThrowIfNull(program, nameof(program));
        _function = function ?? throw new ArgumentNullException(nameof(function));

        _registers = new(function.SelfIdentifier.SourceCodeName);
        foreach (FunctionParameter Parameter in function.Parameters)
        {
            if ((Parameter.Modifiers == FunctionParameterModifier.None) && (Parameter.Type != null)
                && FunctionRegisters.IsKeptInScore(context.TypeReader.Read(Parameter.Type)))
            {
                _registers.AddParameter(Parameter);
            }
        }
        Lowered = new(function, _registers.Parameters, _registers.Locals, _registers.Temporaries, new(),
            IsReturningValue(function));
        _valueLowerer = new(context.ErrorCreator, _registers, constants, program, Lowered);
        _values = new(context.ErrorCreator);
    }


    // Internal methods.
    /* Lowers the function's body, every part of it which the compiler does not turn into commands reported. */
    internal void Lower()
    {
        BoundBlock Body = _function.BoundBody ?? throw new InvalidOperationException(
            $"\"{_function}\" has no bound body to lower.");
        LowerBlock(Body, true);
        if (Lowered.IsReturningValue && (GetLastStatement(Body) is not BoundReturn { Value: not null }))
        {
            _messages.AddError(_context.ErrorCreator.ReturnMissingAtEnd.CreateOptions(
                MemberRelations.GetQualifiedDisplayName(_function)), _context.GetLocation(_function), null);
        }
    }


    // Private static methods.
    /* Whether a function gives its caller a value: one with a return type, or a property's or an indexer's
     * getter. */
    private static bool IsReturningValue(PackFunction function)
    {
        if (MemberRelations.IsAccessor(function))
        {
            IPackAccessorHolder Holder = (IPackAccessorHolder)MemberRelations.GetHoldingMember(function)!;
            return ReferenceEquals(function, Holder.GetFunction);
        }
        return (function is not PackConstructor) && (function.ReturnType != null);
    }

    /* The statement a block ends with, the last one of a block it ends with included, or null for an empty
     * block. */
    private static BoundStatement? GetLastStatement(BoundBlock block)
    {
        BoundStatement? Last = (block.Statements.Count == 0) ? null : block.Statements[^1];
        return (Last is BoundBlock Inner) ? GetLastStatement(Inner) : Last;
    }


    // Private methods.
    /* A block's statements in order, its last one the function's last when the block ends the function. A
     * "return" with no value needs nothing as the function's last statement. */
    private void LowerBlock(BoundBlock block, bool isAtEnd)
    {
        for (int Index = 0; Index < block.Statements.Count; Index++)
        {
            BoundStatement Statement = block.Statements[Index];
            bool IsLast = isAtEnd && (Index == block.Statements.Count - 1);
            if ((Statement is BoundReturn { Value: null }) && IsLast)
            {
                continue;
            }
            if (Statement is BoundBlock Inner)
            {
                LowerBlock(Inner, IsLast);
                continue;
            }

            try
            {
                Lowered.Body.Statements.AddRange(LowerStatement(Statement, IsLast));
            }
            catch (NotLoweredException Problem)
            {
                Report(Problem.Error, Problem.Syntax);
            }
            finally
            {
                _registers.FreeTemporaries();
            }
        }
    }

    private List<LoweredStatement> LowerStatement(BoundStatement statement, bool isLast)
    {
        switch (statement)
        {
            case BoundExpressionStatement { Expression: BoundCall Call }:
                return LowerCall(Call);

            case BoundReturn { Value: not null } Return when isLast:
                return _valueLowerer.LowerReturn(Return.Value);

            case BoundExpressionStatement { Expression: BoundAssignment or BoundCompoundAssignment
                or BoundIncrementOperator } Effect:
                return _valueLowerer.LowerEffect(Effect.Expression);

            case BoundLocalDeclarations Declarations:
                return LowerDeclarations(Declarations);

            default:
                throw new NotLoweredException(_context.ErrorCreator.StatementNotGenerated.CreateOptions(),
                    statement.Syntax);
        }
    }

    /* Locals declared, each of a type a score holds given its register, and its starting value when it has one. */
    private List<LoweredStatement> LowerDeclarations(BoundLocalDeclarations declarations)
    {
        List<LoweredStatement> Statements = new();
        foreach (BoundLocalDeclaration Declaration in declarations.Declarations)
        {
            LocalSymbol Local = Declaration.Local;
            if (Local.IsConstant)
            {
                continue;
            }
            if (!FunctionRegisters.IsKeptInScore(Local.Type))
            {
                throw new NotLoweredException(_context.ErrorCreator.ValueTypeNotGenerated.CreateOptions(
                    Local.Type.ToString()), Declaration.Syntax);
            }

            Register Holder = _registers.GetLocal(Local);
            if (Declaration.Initializer != null)
            {
                Statements.AddRange(_valueLowerer.LowerInto(Declaration.Initializer, Holder));
            }
        }
        return Statements;
    }

    /* A call standing as a statement: one sending a message to every player online, or one to a function of the
     * program's, whose value, when it returns one, nobody uses. */
    private List<LoweredStatement> LowerCall(BoundCall call)
    {
        IntrinsicOperation? Operation = call.Function.Intrinsic;
        if (Operation is not (IntrinsicOperation.SendMessage or IntrinsicOperation.SendActionBar))
        {
            return _valueLowerer.LowerCallStatement(call);
        }
        if (!_values.TryGetMessage(call.Arguments[0], out TextComponentValue? Message,
            out ErrorCreateOptions? Problem))
        {
            throw new NotLoweredException(Problem ?? _context.ErrorCreator.MessageNotKnown.CreateOptions(),
                call.Syntax);
        }
        return new() { new LoweredSendMessage(Message!, Operation == IntrinsicOperation.SendActionBar) };
    }

    /* What the compiler does not turn into commands, at the line of what it is about, in the function's file. */
    private void Report(ErrorCreateOptions error, Statement? where)
    {
        int Line = ((where != null) && (where.Origin.Line != CompilerMessageLocation.LINE_UNKNOWN))
            ? where.Origin.Line : _function.SourceFileOrigin.Line;
        _messages.AddError(error, new CompilerMessageLocation(_function.SourceFile.Path, Line,
            CompilerMessageLocation.COLUMN_UNKNOWN), null);
    }
}
