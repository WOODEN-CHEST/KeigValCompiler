namespace KeigValCompiler.Datapack.NumberProviders;

/* Short ways to build providers, named after the provider types they build, so that an expression tree reads
 * close to the arithmetic it does, as in Add(Mul(x, 10), OneIf(IsAtLeast(y, 5))). Ints and floats convert to
 * constants where a provider is expected. */
internal static class Providers
{
    // Internal static methods.
    /* Ints. */
    internal static IntProvider Score(Register register) => new IntScore(register);

    internal static IntProvider Add(params IntProvider[] inputs) =>
        new IntAggregate(IntAggregateKind.Add, inputs);

    internal static IntProvider Mul(params IntProvider[] inputs) =>
        new IntAggregate(IntAggregateKind.Multiply, inputs);

    internal static IntProvider Avg(params IntProvider[] inputs) =>
        new IntAggregate(IntAggregateKind.Average, inputs);

    internal static IntProvider Min(params IntProvider[] inputs) =>
        new IntAggregate(IntAggregateKind.Minimum, inputs);

    internal static IntProvider Max(params IntProvider[] inputs) =>
        new IntAggregate(IntAggregateKind.Maximum, inputs);

    internal static IntProvider Sub(IntProvider left, IntProvider right) =>
        new IntBinary(IntBinaryKind.Subtract, left, right);

    internal static IntProvider Div(IntProvider left, IntProvider right) =>
        new IntBinary(IntBinaryKind.Divide, left, right);

    internal static IntProvider Mod(IntProvider left, IntProvider right) =>
        new IntBinary(IntBinaryKind.Modulo, left, right);

    internal static IntProvider FloorDiv(IntProvider left, IntProvider right) =>
        new IntBinary(IntBinaryKind.FloorDivide, left, right);

    internal static IntProvider FloorMod(IntProvider left, IntProvider right) =>
        new IntBinary(IntBinaryKind.FloorModulo, left, right);

    internal static IntProvider Pow(IntProvider numberBase, IntProvider exponent) =>
        new IntPower(numberBase, exponent);

    internal static IntProvider Negate(IntProvider input) => new IntUnary(IntUnaryKind.Negate, input);

    internal static IntProvider Abs(IntProvider input) => new IntUnary(IntUnaryKind.Absolute, input);

    internal static IntProvider FromFloat(FloatProvider input) => new IntFromFloat(input);

    internal static IntProvider If(ProviderPredicate condition, IntProvider onTrue, IntProvider onFalse) =>
        new IntConditional(condition, onTrue, onFalse);

    internal static IntProvider Lookup(IntTable table) => new IntTableLookup(table);

    /* 1 where the condition holds and 0 where it does not. */
    internal static IntProvider OneIf(ProviderPredicate condition) => If(condition, 1, 0);

    /* -1, 0 or 1. */
    internal static IntProvider Sign(IntProvider value) => Max(Min(value, 1), -1);

    /* Floats. */
    internal static FloatProvider FromInt(IntProvider input) => new FloatFromInt(input);

    internal static FloatProvider FloatAdd(params FloatProvider[] inputs) =>
        new FloatAggregate(FloatAggregateKind.Add, inputs);

    internal static FloatProvider FloatMul(params FloatProvider[] inputs) =>
        new FloatAggregate(FloatAggregateKind.Multiply, inputs);

    internal static FloatProvider FloatSub(FloatProvider left, FloatProvider right) =>
        new FloatBinary(FloatBinaryKind.Subtract, left, right);

    internal static FloatProvider FloatDiv(FloatProvider left, FloatProvider right) =>
        new FloatBinary(FloatBinaryKind.Divide, left, right);

    internal static FloatProvider FloatSqrt(FloatProvider input) =>
        new FloatUnary(FloatUnaryKind.SquareRoot, input);

    internal static FloatProvider FloatFloor(FloatProvider input) =>
        new FloatUnary(FloatUnaryKind.Floor, input);

    internal static FloatProvider FloatTruncate(FloatProvider input) =>
        new FloatUnary(FloatUnaryKind.Truncate, input);

    internal static FloatProvider FloatIf(ProviderPredicate condition, FloatProvider onTrue,
        FloatProvider onFalse) => new FloatConditional(condition, onTrue, onFalse);

    internal static FloatProvider FloatLookup(FloatTable table) => new FloatTableLookup(table);

    /* Predicates, all int_value_checks but the last three. */
    internal static ProviderPredicate IsAtLeast(IntProvider value, IntProvider min) =>
        new IntValueCheck(value, min, null);

    internal static ProviderPredicate IsAtMost(IntProvider value, IntProvider max) =>
        new IntValueCheck(value, null, max);

    internal static ProviderPredicate IsBetween(IntProvider value, IntProvider min, IntProvider max) =>
        new IntValueCheck(value, min, max);

    internal static ProviderPredicate IsEqual(IntProvider value, IntProvider other) =>
        new IntValueCheck(value, other, other);

    internal static ProviderPredicate IsAbove(IntProvider value, int bound)
    {
        if (bound == int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(bound), "No int is above int.MaxValue.");
        }
        return IsAtLeast(value, bound + 1);
    }

    internal static ProviderPredicate IsBelow(IntProvider value, int bound)
    {
        if (bound == int.MinValue)
        {
            throw new ArgumentOutOfRangeException(nameof(bound), "No int is below int.MinValue.");
        }
        return IsAtMost(value, bound - 1);
    }

    internal static ProviderPredicate Not(ProviderPredicate term) => new InvertedPredicate(term);

    internal static ProviderPredicate AllOf(params ProviderPredicate[] terms) =>
        new CompositePredicate(CompositePredicateKind.AllOf, terms);

    internal static ProviderPredicate AnyOf(params ProviderPredicate[] terms) =>
        new CompositePredicate(CompositePredicateKind.AnyOf, terms);

    /* Programs. */
    internal static ProgramStep Assign(Register target, IntProvider value) => new AssignStep(target, value);

    internal static ProgramStep Loop(ProviderPredicate condition, ProviderProgram body) =>
        new LoopStep(condition, body);
}
