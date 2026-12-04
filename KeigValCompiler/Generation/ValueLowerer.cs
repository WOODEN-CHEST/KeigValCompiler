using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Semantician.Binding;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Generation;

/* Lowers the values of a function's statements, ints and bools, into statements of the intermediate form over the
 * function's registers, as spec/integers.md compiles short unchecked code: every operation is a scoreboard
 * operation, which wraps around as C#'s unchecked arithmetic does, and a constant an operation needs as a score is
 * a register of the program's ConstantPool.
 *
 * Values are worked out as C# works them out, from left to right. An operand which reads a variable is read where
 * it is used, unless an operand worked out after it gives the variable a value, which would change what it reads:
 * it is then copied into a temporary first, so that it keeps the value it had. An assignment's value is the value
 * given, a prefix "++" or "--" gives the variable's new value and a postfix one the value it had. A value is worked
 * out straight into the register it goes to, as "x = a + b" copies a into x and adds b, unless what is worked out
 * after the first step reads or changes the variable that register is, when it goes through a temporary; an
 * operation on the variable itself, as "x = x + 1" and "x = 2 * x", is done in place, as long as the other operand
 * does not change the variable.
 *
 * A bool an operator works out is a condition, a test of registers kept as any-of of all-ofs of single tests: an
 * any-of needed inside an all-of is put into a temporary first, so that writing a condition never makes it larger.
 * It is put into a register, as 1 or 0, only where a value is needed. A comparison with a constant is a test of a
 * range, and one whose answer the constant decides, as "x < int.MinValue", is that constant. "&&" and "||" run their
 * right side only when the left one does not decide: a left side whose value is known decides when lowering, a right
 * side giving no variable a value and calling nothing is lowered as one which always runs, since a test changes
 * nothing, and any other is run by an "if" testing the left side's value, kept in a temporary which the right side's
 * value then replaces. "?:" runs only the value its condition picks, by an "if" whose branches each work out one
 * into the register the value goes to, or the one picked alone when the condition is known.
 *
 * A call to a function of the program's is a call statement, whose arguments are worked out as C# works them out,
 * in the order they are written, and given to the called function's parameters: an argument which calls a function
 * or gives a variable a value is worked out where it is written, into its parameter, or into a temporary when the
 * parameter could be given another value before the call, as what is worked out after it can call a function
 * leading to the one called, or the argument itself can, after it has put a part of its value into the parameter,
 * as the right operand of "x - G(1, 2)" given to G does, or the function calls itself, whose parameters are its own
 * variables. Any other argument is worked out by the call's arguments block, right before the call, into its
 * parameter, in place when it reads the parameter itself, as "n - 1" given to n is, unless what is worked out after
 * it gives a variable it reads a value: then it is worked out where it is written, as such an operand is. A function
 * calling itself gives its parameters their values in an order in which none is read after it is given its new one,
 * and an argument which no order allows is worked out into a temporary where it is written. The function's value
 * goes straight into the register it is needed in.
 *
 * Values read together once all of them are worked out, as a message sent at once reads its values, are worked out
 * as operands in the order given, one reading a variable which a value after it gives a value copied first.
 *
 * What the compiler does not turn into commands throws a NotLoweredException at the part it is about: a checked
 * operation, "/" and "%", a value of a type a score does not hold, a call other than to a function of the
 * program's, and any other value. A value which is never worked out, the one "?:" does not pick when its condition
 * is known, is still lowered for what it reports, into statements nothing keeps. */
internal sealed class ValueLowerer
{
    // Private fields.
    private readonly ErrorRepository _errorCreator;
    private readonly FunctionRegisters _registers;
    private readonly ConstantPool _constants;
    private readonly ProgramLowerer _program;

    /* The function whose values are being lowered. */
    private readonly LoweredFunction _function;

    /* The statements of what is being lowered, in the order they run. */
    private List<LoweredStatement> _output = new();


    // Constructors.
    internal ValueLowerer(ErrorRepository errorCreator,
        FunctionRegisters registers,
        ConstantPool constants,
        ProgramLowerer program,
        LoweredFunction function)
    {
        _errorCreator = errorCreator ?? throw new ArgumentNullException(nameof(errorCreator));
        _registers = registers ?? throw new ArgumentNullException(nameof(registers));
        _constants = constants ?? throw new ArgumentNullException(nameof(constants));
        _program = program ?? throw new ArgumentNullException(nameof(program));
        _function = function ?? throw new ArgumentNullException(nameof(function));
    }


    // Internal methods.
    /* The statements doing what an assignment, a compound assignment, "++" or "--" standing as a statement does,
     * its own value unused. */
    internal List<LoweredStatement> LowerEffect(BoundExpression effect)
    {
        ArgumentNullException.ThrowIfNull(effect, nameof(effect));

        _output = new();
        switch (effect)
        {
            case BoundAssignment Assignment:
                LowerAssignment(Assignment);
                break;

            case BoundCompoundAssignment Compound:
                LowerCompoundAssignment(Compound);
                break;

            case BoundIncrementOperator Increment:
                (Register Target, int Amount) = GetIncrementTarget(Increment);
                Emit(new LoweredAdd(Target, Amount));
                break;

            default:
                throw new ArgumentException($"\"{effect}\" is not an assignment, a compound assignment, \"++\" or "
                    + "\"--\".", nameof(effect));
        }
        return _output;
    }

    /* The statements putting a value into a register, as a local's starting value. */
    internal List<LoweredStatement> LowerInto(BoundExpression value, Register destination)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));
        ArgumentNullException.ThrowIfNull(destination, nameof(destination));

        _output = new();
        LowerValueInto(value, destination);
        return _output;
    }

    /* The statements of a call to a function of the program's standing as a statement, whose value, when it
     * returns one, nobody uses. */
    internal List<LoweredStatement> LowerCallStatement(BoundCall call)
    {
        ArgumentNullException.ThrowIfNull(call, nameof(call));

        _output = new();
        LowerCall(call, null);
        return _output;
    }

    /* The statements working out the condition of an "if" or a loop, and the condition they leave to be tested: a
     * constant, or a test of registers. */
    internal (List<LoweredStatement> Statements, ConditionOperand Condition) LowerTest(BoundExpression condition)
    {
        ArgumentNullException.ThrowIfNull(condition, nameof(condition));

        _output = new();
        ConditionOperand Test = LowerCondition(condition);
        return (_output, Test);
    }

    /* The statements working out values which are read together once all of them are, as a message sent at once
     * reads its values, in the order given, which is C#'s, and each value as an operand: a constant, or the register
     * holding it until the last value is worked out. An operand reading a variable which a value worked out after
     * it gives a value is copied into a temporary first, so that it keeps the value it had. */
    internal (List<LoweredStatement> Statements, List<ScoreOperand> Operands) LowerValues(
        IReadOnlyList<BoundExpression> values)
    {
        ArgumentNullException.ThrowIfNull(values, nameof(values));

        _output = new();
        List<ScoreOperand> Operands = new();
        for (int Index = 0; Index < values.Count; Index++)
        {
            ScoreOperand Operand = LowerOperand(values[Index]);
            if (!Operand.IsConstant && values.Skip(Index + 1).Any(later => IsWrittenIn(later, Operand.Register!)))
            {
                Operand = Capture(Operand);
            }
            Operands.Add(Operand);
        }
        return (_output, Operands);
    }

    /* The statements leaving the function with a value, worked out as an operand: a constant, or the register
     * holding it. */
    internal List<LoweredStatement> LowerReturn(BoundExpression value)
    {
        ArgumentNullException.ThrowIfNull(value, nameof(value));

        _output = new();
        ScoreOperand Operand = LowerOperand(value);
        Emit(Operand.IsConstant ? new LoweredReturn(Operand.Constant) : new LoweredReturn(Operand.Register!));
        return _output;
    }


    // Private static methods.
    private static NotLoweredException NotLowered(ErrorCreateOptions error, BoundNode where)
    {
        return new(error, where.Syntax);
    }

    /* A value's constant, an int, or a bool as 1 or 0, or null for a value which is no constant. */
    private static int? GetConstant(BoundExpression value)
    {
        ConstantValue? Constant = value.ConstantValue;
        if (Constant == null)
        {
            return null;
        }
        return Constant.Kind switch
        {
            ConstantValueKind.Integer => (int)Constant.Integer,
            ConstantValueKind.Boolean => Constant.Boolean ? 1 : 0,
            _ => null
        };
    }

    /* Whether a value of a type a score holds is a bool an operator works out, which is lowered as a condition. */
    private static bool IsConditionExpression(BoundExpression value)
    {
        return (value is BoundUnaryOperator or BoundBinaryOperator)
            && NumericTypes.IsLibraryType(value.Type!, LibraryTypes.Boolean);
    }

    /* The operation a builtin operator of the library's runs, or null for any other operator. */
    private static IntrinsicOperation? GetIntrinsic(OperatorSource source, PackFunction? method)
    {
        return (source == OperatorSource.Declared) ? method?.Intrinsic : null;
    }

    /* Whether a conversion leaves a score as it is: the widening of a smaller integer type or char to int. */
    private static bool IsWideningToInt(BoundConversion conversion)
    {
        LibraryType? From = (conversion.Operand.Type == null) ? null
            : NumericTypes.GetLibraryType(conversion.Operand.Type);
        return (conversion.Conversion.Kind == ConversionKind.ImplicitNumeric)
            && NumericTypes.IsLibraryType(conversion.Type!, LibraryTypes.Int32)
            && ((From == LibraryTypes.Int8) || (From == LibraryTypes.UInt8) || (From == LibraryTypes.Int16)
                || (From == LibraryTypes.UInt16) || (From == LibraryTypes.Char));
    }

    /* Whether working out a value can do more than give it: an assignment, a compound assignment, "++" or "--" in
     * it, or a call, which can do anything. */
    private static bool HasEffect(BoundNode node)
    {
        return (node is BoundAssignment or BoundCompoundAssignment or BoundIncrementOperator
            or BoundNullCoalescingAssignment or BoundCall) || node.Children.Any(HasEffect);
    }

    private static LoweredOperator GetOperator(IntrinsicOperation operation)
    {
        return operation switch
        {
            IntrinsicOperation.Add => LoweredOperator.Add,
            IntrinsicOperation.Subtract => LoweredOperator.Subtract,
            IntrinsicOperation.Multiply => LoweredOperator.Multiply,
            _ => throw new ArgumentException($"{operation} is no operation between two registers.",
                nameof(operation))
        };
    }

    /* The comparison which holds of the operands the other way round: "a < b" is "b > a". */
    private static IntrinsicOperation Flip(IntrinsicOperation comparison)
    {
        return comparison switch
        {
            IntrinsicOperation.LessThan => IntrinsicOperation.GreaterThan,
            IntrinsicOperation.GreaterThan => IntrinsicOperation.LessThan,
            IntrinsicOperation.LessThanOrEqual => IntrinsicOperation.GreaterThanOrEqual,
            IntrinsicOperation.GreaterThanOrEqual => IntrinsicOperation.LessThanOrEqual,
            _ => comparison
        };
    }

    private static bool Evaluate(int left, IntrinsicOperation comparison, int right)
    {
        return comparison switch
        {
            IntrinsicOperation.Equal => left == right,
            IntrinsicOperation.NotEqual => left != right,
            IntrinsicOperation.LessThan => left < right,
            IntrinsicOperation.GreaterThan => left > right,
            IntrinsicOperation.LessThanOrEqual => left <= right,
            IntrinsicOperation.GreaterThanOrEqual => left >= right,
            _ => throw new ArgumentException($"{comparison} is no comparison.", nameof(comparison))
        };
    }

    /* The conditions a condition holds when any of them does: an any-of's, or the condition alone. */
    private static IEnumerable<LoweredCondition> GetTerms(LoweredCondition condition)
    {
        return (condition is LoweredAnyOf AnyOf) ? AnyOf.Conditions : new[] { condition };
    }

    /* The single tests a condition which is no any-of holds when all of them do. */
    private static IEnumerable<LoweredCondition> GetSingleTests(LoweredCondition conjunction)
    {
        return (conjunction is LoweredAllOf AllOf) ? AllOf.Conditions : new[] { conjunction };
    }

    private static LoweredCondition NegateSingleTest(LoweredCondition test)
    {
        return (test is LoweredNot Negated) ? Negated.Condition : new LoweredNot(test);
    }


    // Private methods.
    private void Emit(LoweredStatement statement)
    {
        _output.Add(statement);
    }

    /* The statements an action lowers, as a block of their own, which the statements around it do not hold. */
    private LoweredBlock LowerBlock(Action lower)
    {
        List<LoweredStatement> Outer = _output;
        _output = new();
        try
        {
            lower();
            LoweredBlock Block = new();
            Block.Statements.AddRange(_output);
            return Block;
        }
        finally
        {
            _output = Outer;
        }
    }

    /* The error for a value of a type a score holds which the compiler does not work out. */
    private NotLoweredException NotLoweredValue(BoundExpression value)
    {
        return NotLowered(_errorCreator.ValueNotGenerated.CreateOptions(), value);
    }

    /* Checks that a score holds values of a value's type. */
    private void CheckType(BoundExpression value)
    {
        if (!FunctionRegisters.IsKeptInScore(value.Type))
        {
            throw NotLowered(_errorCreator.ValueTypeNotGenerated.CreateOptions(
                ExpressionBinder.DescribeType(value)), value);
        }
    }

    /* Checks that an operation which can overflow wraps around, as one written in checked code throws instead. */
    private void CheckUnchecked(OverflowContext context, BoundExpression operation)
    {
        if (context == OverflowContext.Checked)
        {
            throw NotLowered(_errorCreator.CheckedArithmeticNotGenerated.CreateOptions(
                LibraryTypes.OverflowException.Name), operation);
        }
    }

    /* The register of a local or a parameter of a type a score holds, which is read. */
    private Register GetVariableRegister(BoundExpression variable)
    {
        Register? Found = variable switch
        {
            BoundLocal Local => _registers.GetLocal(Local.Local),
            BoundParameter Parameter => _registers.Parameters.GetValueOrDefault(Parameter.Parameter),
            _ => null
        };
        return Found ?? throw NotLowered(_errorCreator.ValueNotGenerated.CreateOptions(), variable);
    }

    /* The register of what a value is given to, which is a local or a parameter of a type a score holds. */
    private Register GetTargetRegister(BoundExpression target)
    {
        CheckType(target);
        if (target is not (BoundLocal or BoundParameter))
        {
            throw NotLowered(_errorCreator.ValueNotGenerated.CreateOptions(), target);
        }
        return GetVariableRegister(target);
    }

    /* What a conversion leaving a score as it is converts: one to the same type, and the widening of a smaller
     * integer type or char to int. Any other converts a value of a type a score does not hold. */
    private BoundExpression GetConverted(BoundConversion conversion)
    {
        if ((conversion.Conversion.Kind != ConversionKind.Identity) && !IsWideningToInt(conversion))
        {
            throw NotLowered(_errorCreator.ValueTypeNotGenerated.CreateOptions(
                ExpressionBinder.DescribeType(conversion.Operand)), conversion.Operand);
        }
        return conversion.Operand;
    }

    /* Whether a value is a read of the variable a register is, as it is. */
    private bool IsReadOf(BoundExpression value, Register register)
    {
        BoundExpression Read = value;
        while (Read is BoundConversion { Conversion.Kind: ConversionKind.Identity } Conversion)
        {
            Read = Conversion.Operand;
        }
        return ReferenceEquals(_registers.FindVariable(Read), register);
    }

    /* Whether a value reads the variable a register is, or gives it a value. A temporary is no variable. */
    private bool IsMentionedIn(BoundNode node, Register register)
    {
        return ((node is BoundExpression Value) && ReferenceEquals(_registers.FindVariable(Value), register))
            || node.Children.Any(child => IsMentionedIn(child, register));
    }

    /* Whether working out a value gives the variable a register is a value. */
    private bool IsWrittenIn(BoundNode node, Register register)
    {
        BoundExpression? Target = node switch
        {
            BoundAssignment Assignment => Assignment.Target,
            BoundCompoundAssignment Compound => Compound.Target,
            BoundIncrementOperator Increment => Increment.Target,
            BoundNullCoalescingAssignment Coalescing => Coalescing.Target,
            _ => null
        };
        return ((Target != null) && ReferenceEquals(_registers.FindVariable(Target), register))
            || node.Children.Any(child => IsWrittenIn(child, register));
    }

    /* Values. */
    /* Works out a value into a register. */
    private void LowerValueInto(BoundExpression value, Register destination)
    {
        CheckType(value);
        if (GetConstant(value) is int Constant)
        {
            Emit(new LoweredSet(destination, Constant));
            return;
        }
        if (IsConditionExpression(value))
        {
            StoreCondition(destination, LowerCondition(value));
            return;
        }

        switch (value)
        {
            case BoundLocal or BoundParameter:
                MoveInto(destination, ScoreOperand.FromRegister(GetVariableRegister(value)));
                return;

            case BoundConversion Conversion:
                LowerValueInto(GetConverted(Conversion), destination);
                return;

            case BoundAssignment Assignment:
                MoveInto(destination, LowerAssignment(Assignment));
                return;

            case BoundCompoundAssignment Compound:
                MoveInto(destination, LowerCompoundAssignment(Compound));
                return;

            case BoundIncrementOperator Increment:
                LowerIncrementInto(Increment, destination);
                return;

            case BoundUnaryOperator Unary:
                LowerUnaryInto(Unary, destination);
                return;

            case BoundBinaryOperator Binary:
                LowerBinaryInto(Binary, destination);
                return;

            case BoundCall Call:
                LowerCall(Call, destination);
                return;

            case BoundConditional Conditional:
                LowerConditionalInto(Conditional, destination);
                return;

            default:
                throw NotLoweredValue(value);
        }
    }

    /* Works out a value as an operand: a constant, the register of the variable it reads, which holds it until
     * the variable is next given a value, or a register holding what it works out. */
    private ScoreOperand LowerOperand(BoundExpression value)
    {
        CheckType(value);
        if (GetConstant(value) is int Constant)
        {
            return ScoreOperand.FromConstant(Constant);
        }
        if (IsConditionExpression(value))
        {
            return ToOperand(LowerCondition(value));
        }

        switch (value)
        {
            case BoundLocal or BoundParameter:
                return ScoreOperand.FromRegister(GetVariableRegister(value));

            case BoundConversion Conversion:
                return LowerOperand(GetConverted(Conversion));

            case BoundAssignment Assignment:
                return LowerAssignment(Assignment);

            case BoundCompoundAssignment Compound:
                return LowerCompoundAssignment(Compound);

            case BoundIncrementOperator Increment:
                return LowerIncrement(Increment);

            case BoundUnaryOperator Unary when GetIntrinsic(Unary.Source, Unary.Method) == IntrinsicOperation.Plus:
                return LowerOperand(Unary.Operand);

            case BoundUnaryOperator or BoundBinaryOperator or BoundCall or BoundConditional:
                Register Temporary = _registers.TakeTemporary();
                LowerValueInto(value, Temporary);
                return ScoreOperand.FromRegister(Temporary);

            default:
                throw NotLoweredValue(value);
        }
    }

    /* Puts an operand into a register, unless the register holds it already. */
    private void MoveInto(Register destination, ScoreOperand value)
    {
        if (value.IsConstant)
        {
            Emit(new LoweredSet(destination, value.Constant));
        }
        else if (!ReferenceEquals(value.Register, destination))
        {
            Emit(new LoweredCopy(destination, value.Register!));
        }
    }

    /* An int operand copied into a temporary, as it is before what is worked out after it changes the variable it
     * reads. */
    private ScoreOperand Capture(ScoreOperand operand)
    {
        Register Temporary = _registers.TakeTemporary();
        Emit(new LoweredCopy(Temporary, operand.Register!));
        return ScoreOperand.FromRegister(Temporary);
    }

    /* "target = value", the value worked out into the target's register. Its own value is the value given. */
    private ScoreOperand LowerAssignment(BoundAssignment assignment)
    {
        Register Target = GetTargetRegister(assignment.Target);
        if (GetConstant(assignment.Value) is int Constant)
        {
            Emit(new LoweredSet(Target, Constant));
            return ScoreOperand.FromConstant(Constant);
        }
        LowerValueInto(assignment.Value, Target);
        return ScoreOperand.FromRegister(Target);
    }

    /* "target op= value": the operator run on the target's value and the value, given to the target, in place
     * where it can be. Its own value is the target's new one. "+=", "-=" and "*=" work on ints, and "&=", "|=" and
     * "^=" on bools, as their operators do. */
    private ScoreOperand LowerCompoundAssignment(BoundCompoundAssignment compound)
    {
        Register Target = GetTargetRegister(compound.Target);
        CheckType(compound.Value);
        IntrinsicOperation? Operation = GetIntrinsic(compound.Source, compound.Method);
        bool IsBool = NumericTypes.IsLibraryType(compound.Type!, LibraryTypes.Boolean);
        if ((compound.LeftConversion.Kind != ConversionKind.Identity)
            || (compound.ResultConversion.Kind != ConversionKind.Identity))
        {
            throw NotLowered(_errorCreator.ValueNotGenerated.CreateOptions(), compound);
        }

        switch (Operation)
        {
            case IntrinsicOperation.Add or IntrinsicOperation.Subtract or IntrinsicOperation.Multiply when !IsBool:
                CheckUnchecked(compound.OverflowContext, compound);
                LowerArithmeticInto(compound.Target, GetOperator(Operation.Value), compound.Value, Target);
                return ScoreOperand.FromRegister(Target);

            case IntrinsicOperation.Divide or IntrinsicOperation.Remainder when !IsBool:
                throw NotLowered(_errorCreator.DivisionNotGenerated.CreateOptions((Operation
                    == IntrinsicOperation.Divide) ? KGVL.ASSIGN_DIVIDE : KGVL.ASSIGN_MODULO,
                    LibraryTypes.DivideByZeroException.Name), compound);

            case IntrinsicOperation.And or IntrinsicOperation.Or or IntrinsicOperation.Xor when IsBool:
                ConditionOperand Left = ConditionOperand.FromHolder(Target);
                if (IsWrittenIn(compound.Value, Target))
                {
                    Left = Capture(Left);
                }
                StoreCondition(Target, Combine(Operation.Value, Left, LowerCondition(compound.Value)));
                return ScoreOperand.FromRegister(Target);

            default:
                throw NotLowered(_errorCreator.ValueNotGenerated.CreateOptions(), compound);
        }
    }

    /* The register "++" or "--" changes, an int's, and what it adds to it, 1 or -1. */
    private (Register Target, int Amount) GetIncrementTarget(BoundIncrementOperator increment)
    {
        Register Target = GetTargetRegister(increment.Target);
        if (GetIntrinsic(increment.Source, increment.Method)
            is not (IntrinsicOperation.Increment or IntrinsicOperation.Decrement))
        {
            throw NotLowered(_errorCreator.ValueNotGenerated.CreateOptions(), increment);
        }
        CheckUnchecked(increment.OverflowContext, increment);
        return (Target, increment.IsIncrement ? 1 : -1);
    }

    /* "++" or "--" whose value is used: the variable's new value when written before it, and when written after
     * it, the value it had, kept in a temporary. */
    private ScoreOperand LowerIncrement(BoundIncrementOperator increment)
    {
        (Register Target, int Amount) = GetIncrementTarget(increment);
        if (increment.IsPrefix)
        {
            Emit(new LoweredAdd(Target, Amount));
            return ScoreOperand.FromRegister(Target);
        }
        Register Previous = _registers.TakeTemporary();
        Emit(new LoweredCopy(Previous, Target));
        Emit(new LoweredAdd(Target, Amount));
        return ScoreOperand.FromRegister(Previous);
    }

    /* "++" or "--" worked out into a register: "y = x++" copies x into y before adding to x. */
    private void LowerIncrementInto(BoundIncrementOperator increment, Register destination)
    {
        if (increment.IsPrefix || ReferenceEquals(_registers.FindVariable(increment.Target), destination))
        {
            MoveInto(destination, LowerIncrement(increment));
            return;
        }
        (Register Target, int Amount) = GetIncrementTarget(increment);
        Emit(new LoweredCopy(destination, Target));
        Emit(new LoweredAdd(Target, Amount));
    }

    /* "condition ? whenTrue : whenFalse" worked out into a register, only the value the condition picks running: by
     * an "if" whose branches each work out one of them into the register, or, when the condition is known, the one
     * it picks alone, the other lowered for what it reports into statements nothing keeps. */
    private void LowerConditionalInto(BoundConditional conditional, Register destination)
    {
        ConditionOperand Test = LowerCondition(conditional.Condition);
        if (!Test.IsConstant)
        {
            LoweredBlock Then = LowerBlock(() => LowerValueInto(conditional.WhenTrue, destination));
            LoweredBlock Else = LowerBlock(() => LowerValueInto(conditional.WhenFalse, destination));
            Emit(new LoweredIf(Test.Test!, Then, Else));
            return;
        }

        foreach (BoundExpression Value in new[] { conditional.WhenTrue, conditional.WhenFalse })
        {
            if (ReferenceEquals(Value, Test.Constant ? conditional.WhenTrue : conditional.WhenFalse))
            {
                LowerValueInto(Value, destination);
            }
            else
            {
                LowerBlock(() => LowerValueInto(Value, destination));
            }
        }
    }

    /* Unary "+" and "-" of an int worked out into a register: "-x" is 0 - x, or x times -1 in place. */
    private void LowerUnaryInto(BoundUnaryOperator unary, Register destination)
    {
        switch (GetIntrinsic(unary.Source, unary.Method))
        {
            case IntrinsicOperation.Plus:
                LowerValueInto(unary.Operand, destination);
                return;

            case IntrinsicOperation.Negate:
                CheckUnchecked(unary.OverflowContext, unary);
                ScoreOperand Operand = LowerOperand(unary.Operand);
                if (Operand.IsConstant)
                {
                    Emit(new LoweredSet(destination, unchecked(-Operand.Constant)));
                }
                else if (ReferenceEquals(Operand.Register, destination))
                {
                    Emit(new LoweredOperation(destination, LoweredOperator.Multiply, _constants.GetRegister(-1)));
                }
                else
                {
                    Emit(new LoweredSet(destination, 0));
                    Emit(new LoweredOperation(destination, LoweredOperator.Subtract, Operand.Register!));
                }
                return;

            default:
                throw NotLoweredValue(unary);
        }
    }

    /* An int "+", "-" or "*" worked out into a register. */
    private void LowerBinaryInto(BoundBinaryOperator binary, Register destination)
    {
        IntrinsicOperation? Operation = GetIntrinsic(binary.Source, binary.Method);
        switch (Operation)
        {
            case IntrinsicOperation.Add or IntrinsicOperation.Subtract or IntrinsicOperation.Multiply:
                CheckUnchecked(binary.OverflowContext, binary);
                LowerArithmeticInto(binary.Left, GetOperator(Operation.Value), binary.Right, destination);
                return;

            case IntrinsicOperation.Divide or IntrinsicOperation.Remainder:
                throw NotLowered(_errorCreator.DivisionNotGenerated.CreateOptions((Operation
                    == IntrinsicOperation.Divide) ? KGVL.OPERATOR_DIVIDE : KGVL.OPERATOR_MODULO,
                    LibraryTypes.DivideByZeroException.Name), binary);

            default:
                throw NotLoweredValue(binary);
        }
    }

    /* "left op right" of ints worked out into a register: in place when one operand reads the variable the
     * register is and the other does not change it, the left one, or either for "+" and "*", which give the same
     * the other way round; straight into the register when the right operand does not read or change that
     * variable, the left one going in first; and otherwise through a temporary. */
    private void LowerArithmeticInto(BoundExpression left, LoweredOperator operation, BoundExpression right,
        Register destination)
    {
        if (IsReadOf(left, destination) && !IsWrittenIn(right, destination))
        {
            Apply(destination, operation, LowerOperand(right));
            return;
        }
        if ((operation != LoweredOperator.Subtract) && IsReadOf(right, destination)
            && !IsWrittenIn(left, destination))
        {
            Apply(destination, operation, LowerOperand(left));
            return;
        }
        if (!IsMentionedIn(right, destination))
        {
            LowerValueInto(left, destination);
            Apply(destination, operation, LowerOperand(right));
            return;
        }

        Register Temporary = _registers.TakeTemporary();
        LowerArithmeticInto(left, operation, right, Temporary);
        Emit(new LoweredCopy(destination, Temporary));
    }

    /* "target op= value" on a register: a constant added or removed as it is, but for int.MinValue, which no int
     * holds the size of, nothing for adding 0 or multiplying by 1, 0 for multiplying by 0, and any other constant
     * by an operation with the register holding it. */
    private void Apply(Register target, LoweredOperator operation, ScoreOperand value)
    {
        if (!value.IsConstant)
        {
            Emit(new LoweredOperation(target, operation, value.Register!));
            return;
        }

        int Constant = value.Constant;
        if (operation == LoweredOperator.Multiply)
        {
            if (Constant == 0)
            {
                Emit(new LoweredSet(target, 0));
            }
            else if (Constant != 1)
            {
                Emit(new LoweredOperation(target, LoweredOperator.Multiply, _constants.GetRegister(Constant)));
            }
            return;
        }
        int Amount = (operation == LoweredOperator.Add) ? Constant : unchecked(-Constant);
        if (Amount == int.MinValue)
        {
            Emit(new LoweredOperation(target, LoweredOperator.Add, _constants.GetRegister(int.MinValue)));
        }
        else if (Amount != 0)
        {
            Emit(new LoweredAdd(target, Amount));
        }
    }

    /* Conditions. */
    /* Works out a bool as a condition. */
    private ConditionOperand LowerCondition(BoundExpression value)
    {
        CheckType(value);
        if (GetConstant(value) is int Constant)
        {
            return ConditionOperand.FromConstant(Constant != 0);
        }

        switch (value)
        {
            case BoundUnaryOperator Unary when IsConditionExpression(Unary):
                if (GetIntrinsic(Unary.Source, Unary.Method) != IntrinsicOperation.Not)
                {
                    throw NotLoweredValue(Unary);
                }
                return Negate(LowerCondition(Unary.Operand));

            case BoundBinaryOperator Binary when IsConditionExpression(Binary):
                return LowerConditionOperator(Binary);

            default:
                ScoreOperand Operand = LowerOperand(value);
                return Operand.IsConstant ? ConditionOperand.FromConstant(Operand.Constant != 0)
                    : ConditionOperand.FromHolder(Operand.Register!);
        }
    }

    /* A bool an operator between two values works out: "&&" and "||", a comparison of ints, or an operator of
     * bools. */
    private ConditionOperand LowerConditionOperator(BoundBinaryOperator binary)
    {
        if (binary.Source == OperatorSource.Logical)
        {
            return LowerLogical(binary);
        }
        CheckType(binary.Left);
        CheckType(binary.Right);

        IntrinsicOperation? Operation = GetIntrinsic(binary.Source, binary.Method);
        bool IsBool = NumericTypes.IsLibraryType(binary.Left.Type!, LibraryTypes.Boolean);
        switch (Operation)
        {
            case IntrinsicOperation.Equal or IntrinsicOperation.NotEqual or IntrinsicOperation.LessThan
                or IntrinsicOperation.GreaterThan or IntrinsicOperation.LessThanOrEqual
                or IntrinsicOperation.GreaterThanOrEqual when !IsBool:
                return LowerComparison(binary, Operation.Value);

            case IntrinsicOperation.And or IntrinsicOperation.Or or IntrinsicOperation.Xor or IntrinsicOperation.Equal
                or IntrinsicOperation.NotEqual when IsBool:
                ConditionOperand Left = LowerCondition(binary.Left);
                if (!Left.IsConstant && Left.Test!.Reads.Any(register => IsWrittenIn(binary.Right, register)))
                {
                    Left = Capture(Left);
                }
                return Combine(Operation.Value, Left, LowerCondition(binary.Right));

            default:
                throw NotLoweredValue(binary);
        }
    }

    /* "&&" and "||", whose right side runs only when the left one does not decide the result: decided when lowering
     * when the left side is known, tested along with it when it gives no variable a value and calls nothing, and
     * otherwise run by an "if" testing the left side's value, which a temporary holds until the right side's value
     * replaces it, the temporary already holding the left side when it is one. */
    private ConditionOperand LowerLogical(BoundBinaryOperator logical)
    {
        bool IsAnd = logical.Operator == StatementOperator.ConditionalAnd;
        ConditionOperand Left = LowerCondition(logical.Left);
        if (Left.IsConstant)
        {
            return (Left.Constant == IsAnd) ? LowerCondition(logical.Right) : Left;
        }
        if (!HasEffect(logical.Right))
        {
            ConditionOperand Right = LowerCondition(logical.Right);
            return IsAnd ? And(Left, Right) : Or(Left, Right);
        }

        Register Result;
        if ((Left.Holder != null)
            && _registers.Temporaries.Contains(Left.Holder, ReferenceEqualityComparer.Instance))
        {
            Result = Left.Holder;
        }
        else
        {
            Result = _registers.TakeTemporary();
            StoreCondition(Result, Left);
        }
        LoweredCondition IsUndecided = ConditionOperand.FromHolder(Result).Test!;
        LoweredBlock RightSide = LowerBlock(() => StoreCondition(Result, LowerCondition(logical.Right)));
        Emit(new LoweredIf(IsAnd ? IsUndecided : new LoweredNot(IsUndecided), RightSide, new()));
        return ConditionOperand.FromHolder(Result);
    }

    /* A comparison of two ints, the left operand copied first when the right one changes the variable it reads. */
    private ConditionOperand LowerComparison(BoundBinaryOperator comparison, IntrinsicOperation operation)
    {
        ScoreOperand Left = LowerOperand(comparison.Left);
        if (!Left.IsConstant && IsWrittenIn(comparison.Right, Left.Register!))
        {
            Left = Capture(Left);
        }
        ScoreOperand Right = LowerOperand(comparison.Right);

        if (Left.IsConstant && Right.IsConstant)
        {
            return ConditionOperand.FromConstant(Evaluate(Left.Constant, operation, Right.Constant));
        }
        if (Left.IsConstant)
        {
            return CompareWithConstant(Right.Register!, Flip(operation), Left.Constant);
        }
        if (Right.IsConstant)
        {
            return CompareWithConstant(Left.Register!, operation, Right.Constant);
        }

        LoweredComparisonOperator Operator = operation switch
        {
            IntrinsicOperation.LessThan => LoweredComparisonOperator.Less,
            IntrinsicOperation.LessThanOrEqual => LoweredComparisonOperator.LessOrEqual,
            IntrinsicOperation.GreaterThanOrEqual => LoweredComparisonOperator.GreaterOrEqual,
            IntrinsicOperation.GreaterThan => LoweredComparisonOperator.Greater,
            _ => LoweredComparisonOperator.Equal
        };
        LoweredCondition Test = new LoweredComparison(Left.Register!, Operator, Right.Register!);
        return ConditionOperand.FromTest((operation == IntrinsicOperation.NotEqual) ? new LoweredNot(Test) : Test);
    }

    /* A register compared with a constant, as a test of the range of values which pass. Where the constant
     * decides the answer for every value, as for "x < int.MinValue" and "x <= int.MaxValue", that answer is a
     * constant, as no range would hold it. */
    private ConditionOperand CompareWithConstant(Register register, IntrinsicOperation operation, int constant)
    {
        return operation switch
        {
            IntrinsicOperation.Equal => ConditionOperand.FromTest(new LoweredRangeTest(register, constant,
                constant)),
            IntrinsicOperation.NotEqual => ConditionOperand.FromTest(new LoweredNot(new LoweredRangeTest(register,
                constant, constant))),
            IntrinsicOperation.LessThan => (constant == int.MinValue) ? ConditionOperand.FromConstant(false)
                : ConditionOperand.FromTest(new LoweredRangeTest(register, int.MinValue, constant - 1)),
            IntrinsicOperation.LessThanOrEqual => (constant == int.MaxValue) ? ConditionOperand.FromConstant(true)
                : ConditionOperand.FromTest(new LoweredRangeTest(register, int.MinValue, constant)),
            IntrinsicOperation.GreaterThan => (constant == int.MaxValue) ? ConditionOperand.FromConstant(false)
                : ConditionOperand.FromTest(new LoweredRangeTest(register, constant + 1, int.MaxValue)),
            IntrinsicOperation.GreaterThanOrEqual => (constant == int.MinValue) ? ConditionOperand.FromConstant(true)
                : ConditionOperand.FromTest(new LoweredRangeTest(register, constant, int.MaxValue)),
            _ => throw new ArgumentException($"{operation} is no comparison.", nameof(operation))
        };
    }

    /* "&", "|", "^", "==" or "!=" of two bools, both worked out already. */
    private ConditionOperand Combine(IntrinsicOperation operation, ConditionOperand left, ConditionOperand right)
    {
        return operation switch
        {
            IntrinsicOperation.And => And(left, right),
            IntrinsicOperation.Or => Or(left, right),
            IntrinsicOperation.Equal => Equal(left, right),
            IntrinsicOperation.Xor or IntrinsicOperation.NotEqual => Negate(Equal(left, right)),
            _ => throw new ArgumentException($"{operation} is no operator of bools.", nameof(operation))
        };
    }

    /* Both conditions hold: all-of their single tests, an any-of among them put into a temporary first. */
    private ConditionOperand And(ConditionOperand left, ConditionOperand right)
    {
        if (left.IsConstant)
        {
            return left.Constant ? right : left;
        }
        if (right.IsConstant)
        {
            return right.Constant ? left : right;
        }
        List<LoweredCondition> Tests = new();
        foreach (ConditionOperand Operand in new[] { left, right })
        {
            LoweredCondition Conjunction = (Operand.Test is LoweredAnyOf) ? Materialize(Operand).Test!
                : Operand.Test!;
            Tests.AddRange(GetSingleTests(Conjunction));
        }
        return ConditionOperand.FromTest(new LoweredAllOf(Tests));
    }

    /* Either condition holds: any-of the conditions each holds when any of them does. */
    private ConditionOperand Or(ConditionOperand left, ConditionOperand right)
    {
        if (left.IsConstant)
        {
            return left.Constant ? left : right;
        }
        if (right.IsConstant)
        {
            return right.Constant ? right : left;
        }
        return ConditionOperand.FromTest(new LoweredAnyOf(GetTerms(left.Test!).Concat(GetTerms(right.Test!))));
    }

    /* The condition holding when another does not, its negation taken down to its single tests. */
    private ConditionOperand Negate(ConditionOperand condition)
    {
        switch (condition.Test)
        {
            case null:
                return ConditionOperand.FromConstant(!condition.Constant);

            case LoweredAllOf AllOf:
                return ConditionOperand.FromTest(new LoweredAnyOf(AllOf.Conditions.Select(NegateSingleTest)));

            case LoweredAnyOf AnyOf:
                ConditionOperand Negated = Negate(ConditionOperand.FromTest(AnyOf.Conditions[0]));
                foreach (LoweredCondition Term in AnyOf.Conditions.Skip(1))
                {
                    Negated = And(Negated, Negate(ConditionOperand.FromTest(Term)));
                }
                return Negated;

            default:
                return ConditionOperand.FromTest(NegateSingleTest(condition.Test));
        }
    }

    /* Whether two bools are the same: one compared with a constant is the other or its negation, and otherwise
     * the registers holding them are compared. */
    private ConditionOperand Equal(ConditionOperand left, ConditionOperand right)
    {
        if (left.IsConstant)
        {
            return left.Constant ? right : Negate(right);
        }
        if (right.IsConstant)
        {
            return right.Constant ? left : Negate(left);
        }
        return ConditionOperand.FromTest(new LoweredComparison(Materialize(left).Holder!,
            LoweredComparisonOperator.Equal, Materialize(right).Holder!));
    }

    /* A condition put into a temporary, as 1 or 0, unless it is a constant or a register holds it already. */
    private ConditionOperand Materialize(ConditionOperand condition)
    {
        if (condition.IsConstant || (condition.Holder != null))
        {
            return condition;
        }
        Register Temporary = _registers.TakeTemporary();
        Emit(new LoweredSetCondition(Temporary, condition.Test!));
        return ConditionOperand.FromHolder(Temporary);
    }

    /* A condition put into a temporary as it holds now, before what is worked out after it changes a variable it
     * reads. */
    private ConditionOperand Capture(ConditionOperand condition)
    {
        Register Temporary = _registers.TakeTemporary();
        Emit((condition.Holder != null) ? new LoweredCopy(Temporary, condition.Holder)
            : new LoweredSetCondition(Temporary, condition.Test!));
        return ConditionOperand.FromHolder(Temporary);
    }

    /* A condition as an operand: a constant, or the register holding it, as 1 or 0. */
    private ScoreOperand ToOperand(ConditionOperand condition)
    {
        if (condition.IsConstant)
        {
            return ScoreOperand.FromConstant(condition.Constant ? 1 : 0);
        }
        return ScoreOperand.FromRegister(Materialize(condition).Holder!);
    }

    /* Puts a condition into a register, as 1 or 0. One which is not a single test and reads the register goes
     * through a temporary, since it is worked out a test at a time. */
    private void StoreCondition(Register destination, ConditionOperand condition)
    {
        if (condition.IsConstant)
        {
            Emit(new LoweredSet(destination, condition.Constant ? 1 : 0));
            return;
        }
        if (condition.Holder != null)
        {
            MoveInto(destination, ScoreOperand.FromRegister(condition.Holder));
            return;
        }
        LoweredCondition Test = condition.Test!;
        if (Test.IsSingleTest || !Test.Reads.Contains(destination))
        {
            Emit(new LoweredSetCondition(destination, Test));
            return;
        }
        Register Temporary = _registers.TakeTemporary();
        Emit(new LoweredSetCondition(Temporary, Test));
        Emit(new LoweredCopy(destination, Temporary));
    }

    /* Calls. */
    /* A call to a function of the program's, its value going into a register, or nowhere for a function returning
     * nothing or a value nobody uses. The arguments worked out where they are written are worked out first, in the
     * order they are written, then the call statement's arguments block gives every parameter its value. */
    private void LowerCall(BoundCall call, Register? result)
    {
        LoweredFunction Callee = _program.GetCallee(call);
        bool IsCallToSelf = ReferenceEquals(Callee, _function);
        Register[] Parameters = Callee.Function.Parameters.Select(parameter => Callee.Parameters[parameter])
            .ToArray();

        /* Where each argument worked out where it is written goes, by the argument's position; null for one the
         * arguments block works out. */
        Register?[] WrittenFirst = new Register?[Parameters.Length];
        for (int Turn = 0; Turn < call.RunOrder.Count; Turn++)
        {
            int Position = call.RunOrder[Turn];
            BoundExpression[] Later = call.RunOrder.Skip(Turn + 1).Select(later => call.Arguments[later]).ToArray();
            if (IsWorkedOutLast(call.Arguments[Position], Later))
            {
                continue;
            }
            bool CanParameterChange = IsCallToSelf || IsGivenInParts(call.Arguments[Position], Callee)
                || Later.Any(later => CanLeadTo(later, Callee));
            WrittenFirst[Position] = CanParameterChange ? _registers.TakeTemporary() : Parameters[Position];
        }
        List<int> Order = IsCallToSelf ? OrderOwnParameters(call, Parameters, WrittenFirst)
            : Enumerable.Range(0, Parameters.Length).ToList();

        foreach (int Position in call.RunOrder)
        {
            if (WrittenFirst[Position] is Register Destination)
            {
                LowerValueInto(call.Arguments[Position], Destination);
            }
        }

        List<LoweredStatement> Before = _output;
        _output = new();
        foreach (int Position in Order)
        {
            if (WrittenFirst[Position] is Register Holder)
            {
                MoveInto(Parameters[Position], ScoreOperand.FromRegister(Holder));
            }
            else
            {
                LowerValueInto(call.Arguments[Position], Parameters[Position]);
            }
        }
        LoweredBlock Arguments = new();
        Arguments.Statements.AddRange(_output);
        _output = Before;
        Emit(new LoweredCall(Callee, Arguments, result));
    }

    /* Whether an argument can be worked out by the call's arguments block, after the arguments written after it:
     * one which does nothing but give its value, and reads no variable which those give a value. */
    private bool IsWorkedOutLast(BoundExpression argument, IEnumerable<BoundExpression> later)
    {
        if (HasEffect(argument))
        {
            return false;
        }
        List<Register> Read = GetVariablesRead(argument).ToList();
        return !later.Any(other => Read.Any(register => IsWrittenIn(other, register)));
    }

    /* The registers of the variables a value reads. */
    private IEnumerable<Register> GetVariablesRead(BoundNode node)
    {
        Register? Variable = (node is BoundExpression Value) ? _registers.FindVariable(Value) : null;
        IEnumerable<Register> Below = node.Children.SelectMany(GetVariablesRead);
        return (Variable == null) ? Below : Below.Prepend(Variable);
    }

    /* Whether working out a value into a register gives the register a part of the value before a call which can
     * lead to a function runs, which can give the register another value when it is one of that function's
     * parameters: int arithmetic, whose left operand goes into the register before its right one is worked out,
     * with such a call in its right operand, or in its left one where that is given in parts itself, and "?:" with
     * either value so. Any other value goes into the register once all it runs has run, as a call, whose value is
     * stored when it returns, does. */
    private bool IsGivenInParts(BoundExpression value, LoweredFunction callee)
    {
        if ((GetConstant(value) != null) || IsConditionExpression(value))
        {
            return false;
        }
        return value switch
        {
            BoundConversion Conversion => IsGivenInParts(Conversion.Operand, callee),
            BoundUnaryOperator Unary when GetIntrinsic(Unary.Source, Unary.Method) == IntrinsicOperation.Plus
                => IsGivenInParts(Unary.Operand, callee),
            BoundBinaryOperator Binary => IsGivenInParts(Binary.Left, callee) || CanLeadTo(Binary.Right, callee),
            BoundConditional Conditional => IsGivenInParts(Conditional.WhenTrue, callee)
                || IsGivenInParts(Conditional.WhenFalse, callee),
            _ => false
        };
    }

    /* Whether working out a value can lead to a call of a function: whether it calls a function which can, or one
     * the compiler does not turn into commands, which is reported when it is reached. */
    private bool CanLeadTo(BoundNode node, LoweredFunction callee)
    {
        if (node is BoundCall Call)
        {
            LoweredFunction? Called = _program.FindCallee(Call);
            if ((Called == null) || _program.CanLeadTo(Called, callee))
            {
                return true;
            }
        }
        return node.Children.Any(child => CanLeadTo(child, callee));
    }

    /* The order in which the arguments block of a function's call to itself gives the parameters, which are its
     * own variables, their values: one in which no argument the block works out reads a parameter after it has
     * been given its new value. Where no order is, an argument the block would work out is worked out where it is
     * written instead, into a temporary, which reads no parameter in the block. */
    private List<int> OrderOwnParameters(BoundCall call, Register[] parameters, Register?[] writtenFirst)
    {
        List<int> Remaining = Enumerable.Range(0, parameters.Length).ToList();
        List<int> Order = new();
        while (Remaining.Count > 0)
        {
            int Next = Remaining.FindIndex(position => !Remaining.Any(other => (other != position)
                && IsReadBeforeWrite(call, parameters, writtenFirst, other, position)));
            if (Next >= 0)
            {
                Order.Add(Remaining[Next]);
                Remaining.RemoveAt(Next);
                continue;
            }
            int Reader = Remaining.First(other => Remaining.Any(position => (other != position)
                && IsReadBeforeWrite(call, parameters, writtenFirst, other, position)));
            writtenFirst[Reader] = _registers.TakeTemporary();
        }
        return Order;
    }

    /* Whether the arguments block's work for one argument reads the parameter which its work for another gives a
     * new value, so that it has to come first: an argument the block works out reads what it mentions, and one
     * worked out where it is written reads only the register holding it. */
    private bool IsReadBeforeWrite(BoundCall call,
        Register[] parameters,
        Register?[] writtenFirst,
        int reader,
        int writer)
    {
        bool IsWritten = (writtenFirst[writer] != null) || !IsReadOf(call.Arguments[writer], parameters[writer]);
        return IsWritten && (writtenFirst[reader] == null)
            && IsMentionedIn(call.Arguments[reader], parameters[writer]);
    }
}
