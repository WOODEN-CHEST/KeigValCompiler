using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Semantician.Binding;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Generation;

/* Lowers a function's bound body into the intermediate form, statement by statement, over registers of the
 * function's own: one for each parameter passed by value and each local of a type a score holds, int or bool, and
 * temporaries, which each statement takes as it needs them and frees when it is lowered. A block written inside the
 * body is lowered with the statements around it, as its locals have registers of their own. A local's declaration
 * gives it its starting value, and a constant's needs nothing, as each use of a constant is its value; an
 * assignment, a compound assignment, "++" and "--" standing as statements, and a call to a function of the
 * program's are lowered by the ValueLowerer. A call sending a message known when compiling to the server, the
 * audience of every player online, is a message sent, as spec/audiences.md gives it.
 *
 * Control flow keeps its shape: an "if" is an "if" of the intermediate form with a block for each branch, after the
 * statements working its condition out, and a loop is a loop with blocks for its condition, its body and its
 * iterators, a "for"'s first part lowered before it; "break", "continue" and "return" are statements of their own
 * wherever they are, a "return" working its value out first. A condition known when compiling picks its branch
 * then, a "while" or a "for" whose condition is always false runs only what works its condition out, and one which
 * is always true runs until it is left. A "return" with no value as the function's last statement needs nothing.
 * Code after a statement which never reaches its end can never run, and is lowered for what it reports alone, as
 * is a branch its condition never takes. A function returning a value whose body's end can be reached, as C# works
 * reachability out, is reported at its declaration, since the parse tree keeps no place for a body's end.
 *
 * Every other statement, call and value is reported as one the compiler does not turn into commands, at the line of
 * what it is about, and none is dropped: the first such part of a statement gives up the statement, and the blocks
 * of an "if" or a loop whose condition is given up are still lowered for what they report. A message made of values
 * known when compiling which no command can hold is reported as what is wrong with it. */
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

    /* The loops being lowered, by the label their bound "break" and "continue" statements name them by. */
    private readonly Dictionary<LoopLabel, LoweredLoopLabel> _loops = new(ReferenceEqualityComparer.Instance);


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
        SemanticType? ReturnType = (function.ReturnType == null) ? null
            : context.TypeReader.Read(function.ReturnType);
        bool IsReturningBool = (ReturnType != null) && NumericTypes.IsLibraryType(ReturnType, LibraryTypes.Boolean);
        Lowered = new(function, _registers.Parameters, _registers.Locals, _registers.Temporaries, new(),
            IsReturningValue(function), IsReturningBool, _registers.ReturnedValue, _registers.Outcome);
        _valueLowerer = new(context.ErrorCreator, _registers, constants, program, Lowered);
        _values = new(context.ErrorCreator);
    }


    // Internal methods.
    /* Lowers the function's body, every part of it which the compiler does not turn into commands reported. */
    internal void Lower()
    {
        BoundBlock Body = _function.BoundBody ?? throw new InvalidOperationException(
            $"\"{_function}\" has no bound body to lower.");
        LowerStatements(Body.Statements, Lowered.Body, true);
        if (Lowered.IsReturningValue && EndReachability.CanReachEnd(Body))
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


    // Private methods.
    /* Statements in order, into a block, the last of them the function's last when they end the function. A block
     * written among them is lowered with them. Once the block holds a statement which never reaches its end, the
     * statements after it can never run, and are lowered for what they report into a block nothing keeps. */
    private void LowerStatements(IReadOnlyList<BoundStatement> statements, LoweredBlock target, bool isAtEnd)
    {
        for (int Index = 0; Index < statements.Count; Index++)
        {
            BoundStatement Statement = statements[Index];
            bool IsLast = isAtEnd && (Index == statements.Count - 1);
            LoweredBlock Into = PathAnalysis.CanReachEnd(target) ? target : new();
            if (Statement is BoundBlock Inner)
            {
                LowerStatements(Inner.Statements, Into, IsLast);
                continue;
            }

            try
            {
                LowerStatement(Statement, Into, IsLast);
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

    /* A block of its own, as an "if"'s branch or a loop's body. */
    private LoweredBlock LowerBlock(BoundBlock block)
    {
        LoweredBlock Lowered = new();
        LowerStatements(block.Statements, Lowered, false);
        return Lowered;
    }

    private void LowerStatement(BoundStatement statement, LoweredBlock target, bool isLast)
    {
        switch (statement)
        {
            case BoundExpressionStatement { Expression: BoundCall Call }:
                target.Statements.AddRange(LowerCall(Call));
                return;

            case BoundExpressionStatement { Expression: BoundAssignment or BoundCompoundAssignment
                or BoundIncrementOperator } Effect:
                target.Statements.AddRange(_valueLowerer.LowerEffect(Effect.Expression));
                return;

            case BoundLocalDeclarations Declarations:
                target.Statements.AddRange(LowerDeclarations(Declarations));
                return;

            case BoundReturn { Value: null }:
                if (!isLast)
                {
                    target.Statements.Add(new LoweredReturn());
                }
                return;

            case BoundReturn Return:
                target.Statements.AddRange(_valueLowerer.LowerReturn(Return.Value!));
                return;

            case BoundIf If:
                LowerIf(If, target, isLast);
                return;

            case BoundWhile While:
                LowerLoop(While.Label, true, Array.Empty<BoundStatement>(), While.Condition, While.Body,
                    Array.Empty<BoundStatement>(), target);
                return;

            case BoundDoWhile Do:
                LowerLoop(Do.Label, false, Array.Empty<BoundStatement>(), Do.Condition, Do.Body,
                    Array.Empty<BoundStatement>(), target);
                return;

            case BoundFor For:
                LowerLoop(For.Label, true, For.Initializers, For.Condition, For.Body, For.Iterators, target);
                return;

            case BoundBreak Break:
                target.Statements.Add(new LoweredBreak(GetLoop(Break.Loop)));
                return;

            case BoundContinue Continue:
                target.Statements.Add(new LoweredContinue(GetLoop(Continue.Loop)));
                return;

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

    /* "if": the statements working its condition out, then an "if" with a block for each branch, or, when the
     * condition is known, the branch it picks among the statements around it. When the condition is given up, its
     * branches are still lowered for what they report. */
    private void LowerIf(BoundIf statement, LoweredBlock target, bool isLast)
    {
        ConditionOperand? Condition = LowerCondition(statement.Condition, target);
        BoundBlock Else = statement.ElseBody ?? new(null, Array.Empty<LocalSymbol>(), Array.Empty<BoundStatement>());
        if ((Condition == null) || !Condition.IsConstant)
        {
            LoweredBlock Then = LowerBlock(statement.Body);
            LoweredBlock Otherwise = LowerBlock(Else);
            if ((Condition != null) && ((Then.Statements.Count > 0) || (Otherwise.Statements.Count > 0)))
            {
                target.Statements.Add(new LoweredIf(Condition.Test!, Then, Otherwise));
            }
            return;
        }

        LowerStatements(statement.Body.Statements, Condition.Constant ? target : new(), isLast);
        LowerStatements(Else.Statements, Condition.Constant ? new() : target, isLast);
    }

    /* A loop: a "for"'s first part, then the loop, with the statements working out its condition, its body and its
     * iterators, each a block of its own; or, for a loop testing first whose condition is always false, the
     * statements working out its condition alone, its body and iterators lowered for what they report, and for a
     * "do" whose condition is always false and whose body neither breaks nor continues, the body and the statements
     * working out the condition among the statements around them. A loop whose condition is given up is not made,
     * and its parts are lowered for what they report. */
    private void LowerLoop(LoopLabel label,
        bool isTestedFirst,
        IReadOnlyList<BoundStatement> initializers,
        BoundExpression? condition,
        BoundBlock body,
        IReadOnlyList<BoundStatement> iterators,
        LoweredBlock target)
    {
        LowerStatements(initializers, target, false);
        LoweredLoopLabel Label = new();
        _loops.Add(label, Label);

        LoweredBlock ConditionBlock = new();
        ConditionOperand? Condition = ConditionOperand.FromConstant(true);
        if (isTestedFirst && (condition != null))
        {
            Condition = LowerCondition(condition, ConditionBlock);
        }
        LoweredBlock Body = LowerBlock(body);
        if (!isTestedFirst)
        {
            Condition = LowerCondition(condition!, ConditionBlock);
        }
        LoweredBlock Iterators = new();
        LowerStatements(iterators, Iterators, false);

        if (Condition == null)
        {
            return;
        }
        if (Condition.IsConstant && !Condition.Constant && isTestedFirst)
        {
            target.Statements.AddRange(ConditionBlock.Statements);
            return;
        }
        if (Condition.IsConstant && !Condition.Constant
            && ((PathAnalysis.GetEnds(Body) & (PathEnds.Break | PathEnds.Continue)) == PathEnds.None))
        {
            target.Statements.AddRange(Body.Statements);
            if (PathAnalysis.CanReachEnd(Body))
            {
                target.Statements.AddRange(ConditionBlock.Statements);
            }
            return;
        }
        target.Statements.Add(Condition.IsConstant
            ? new LoweredLoop(Label, isTestedFirst, ConditionBlock, Condition.Constant, Body, Iterators)
            : new LoweredLoop(Label, isTestedFirst, ConditionBlock, Condition.Test!, Body, Iterators));
    }

    /* The statements working out a condition, into a block, and the condition they leave to be tested; or null when
     * the compiler does not turn the condition into commands, which has been reported. */
    private ConditionOperand? LowerCondition(BoundExpression condition, LoweredBlock target)
    {
        try
        {
            (List<LoweredStatement> Statements, ConditionOperand Test) = _valueLowerer.LowerTest(condition);
            target.Statements.AddRange(Statements);
            return Test;
        }
        catch (NotLoweredException Problem)
        {
            Report(Problem.Error, Problem.Syntax);
            return null;
        }
    }

    /* The loop a "break" or a "continue" names, which is being lowered around it. */
    private LoweredLoopLabel GetLoop(LoopLabel label)
    {
        if (!_loops.TryGetValue(label, out LoweredLoopLabel? Found))
        {
            throw new InvalidOperationException("A \"break\" or a \"continue\" names a loop which is not being "
                + "lowered around it.");
        }
        return Found;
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
