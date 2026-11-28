namespace KeigValCompiler.Datapack.NumberProviders;

/* "sub", "div", "mod", "floor_div" and "floor_mod" of a left and a right input, both evaluated, the left first.
 * As in Java: "sub" is Math.subtractExact and "floor_div" Math.floorDivExact, which throw when the result
 * leaves int's range; "div" and "mod" are the plain operators, which truncate towards zero and wrap, so
 * MIN_VALUE / -1 is MIN_VALUE and x % -1 is 0; "floor_mod" is Math.floorMod. A zero divisor throws in all four.
 * C# throws for MIN_VALUE / -1 and MIN_VALUE % -1 where Java does not, so those are worked out here. */
internal sealed class IntBinary : IntProvider
{
    // Internal fields.
    internal IntBinaryKind Kind { get; private init; }
    internal IntProvider Left { get; private init; }
    internal IntProvider Right { get; private init; }


    // Constructors.
    internal IntBinary(IntBinaryKind kind, IntProvider left, IntProvider right)
    {
        Kind = kind;
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }


    // Internal methods.
    internal override int Evaluate(EvaluationContext context)
    {
        context.CountNode();
        int LeftValue = Left.Evaluate(context);
        int RightValue = Right.Evaluate(context);
        if (Kind == IntBinaryKind.Subtract)
        {
            return NarrowToInt((long)LeftValue - RightValue);
        }

        if (RightValue == 0)
        {
            throw new ProviderFailureException($"{LeftValue} is divided by zero.");
        }
        return Kind switch
        {
            IntBinaryKind.Divide => (RightValue == -1) ? unchecked(-LeftValue) : (LeftValue / RightValue),
            IntBinaryKind.Modulo => (RightValue == -1) ? 0 : (LeftValue % RightValue),
            IntBinaryKind.FloorDivide => NarrowToInt(FloorDivide(LeftValue, RightValue)),
            IntBinaryKind.FloorModulo => (RightValue == -1) ? 0 : FloorModulo(LeftValue, RightValue),
            _ => throw new InvalidOperationException($"{Kind} is not a binary provider.")
        };
    }

    internal override void Write(ProviderWriter writer)
    {
        writer.BeginTypedObject(GetTypeName(Kind));
        writer.WriteKey(ProviderSyntax.KEY_LEFT);
        Left.Write(writer);
        writer.WriteKey(ProviderSyntax.KEY_RIGHT);
        Right.Write(writer);
        writer.EndObject();
    }


    // Private methods.
    /* In a long, so that MIN_VALUE / -1 comes out as 2^31 for NarrowToInt to refuse, as floorDivExact does. */
    private static long FloorDivide(int value, int divisor)
    {
        long Quotient = (long)value / divisor;
        if ((((long)value % divisor) != 0L) && ((value < 0) != (divisor < 0)))
        {
            Quotient--;
        }
        return Quotient;
    }

    private static int FloorModulo(int value, int divisor)
    {
        int Remainder = value % divisor;
        if ((Remainder != 0) && ((Remainder < 0) != (divisor < 0)))
        {
            Remainder += divisor;
        }
        return Remainder;
    }

    private static string GetTypeName(IntBinaryKind kind)
    {
        return kind switch
        {
            IntBinaryKind.Subtract => ProviderSyntax.TYPE_SUB,
            IntBinaryKind.Divide => ProviderSyntax.TYPE_DIV,
            IntBinaryKind.Modulo => ProviderSyntax.TYPE_MOD,
            IntBinaryKind.FloorDivide => ProviderSyntax.TYPE_FLOOR_DIV,
            IntBinaryKind.FloorModulo => ProviderSyntax.TYPE_FLOOR_MOD,
            _ => throw new InvalidOperationException($"{kind} is not a binary provider.")
        };
    }
}
