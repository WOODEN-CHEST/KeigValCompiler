using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Bound;

/* A call to a function: of the object the receiver is, or a static one or one a namespace holds, which has no
 * receiver. The function is the one overload resolution chose, as a name finds it: an override is found as the
 * function it overrides, and which body runs is decided by the object when the code runs, but for a call through
 * "base", which runs the implementation the base class has.
 *
 * There is an argument for each parameter, in the order of the parameters, converted to the parameter's type:
 * a parameter no argument was written for has its default value, and a "params" parameter given its values one by
 * one has an array holding them, empty when there are none. An argument passed "ref", "out" or "in" is the
 * variable itself, of the parameter's type. The arguments are worked out in the order they are written, as in C#,
 * then the ones filled in. Its type is what the function returns, or void. */
internal sealed class BoundCall : BoundExpression
{
    // Internal fields.
    internal BoundExpression? Receiver { get; private init; }
    internal PackFunction Function { get; private init; }

    /* The type holding the function as it is seen where it is named; null for one a namespace holds. */
    internal DeclaredType? ContainingType { get; private init; }

    /* The types given to the function's own generic parameters, in their order; empty for a function without
     * any. */
    internal IReadOnlyList<SemanticType> TypeArguments { get; private init; }

    /* One for each parameter, in the order of the parameters. */
    internal IReadOnlyList<BoundExpression> Arguments { get; private init; }

    /* How each argument is passed, in the order of the parameters: by value, or as written with "ref", "out" or
     * "in". An "in" parameter given an argument written without "in" is given the variable itself, as C# gives
     * it, when the argument is a variable "in" could pass, of the parameter's very type, and a copy of its value
     * otherwise. */
    internal IReadOnlyList<FunctionParameterModifier> ArgumentPassing { get; private init; }

    /* The positions of the arguments, in the order they are worked out. */
    internal IReadOnlyList<int> RunOrder { get; private init; }

    internal override IEnumerable<BoundNode> Children =>
        ((Receiver == null) ? Array.Empty<BoundNode>() : new BoundNode[] { Receiver })
            .Concat(RunOrder.Select(position => Arguments[position]));


    // Constructors.
    internal BoundCall(Statement syntax,
        BoundExpression? receiver,
        PackFunction function,
        DeclaredType? containingType,
        IReadOnlyList<SemanticType> typeArguments,
        IReadOnlyList<BoundExpression> arguments,
        IReadOnlyList<FunctionParameterModifier> argumentPassing,
        IReadOnlyList<int> runOrder,
        SemanticType type)
        : base(syntax, type ?? throw new ArgumentNullException(nameof(type)), null)
    {
        Receiver = receiver;
        Function = function ?? throw new ArgumentNullException(nameof(function));
        ContainingType = containingType;
        TypeArguments = typeArguments ?? throw new ArgumentNullException(nameof(typeArguments));
        Arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        ArgumentPassing = argumentPassing ?? throw new ArgumentNullException(nameof(argumentPassing));
        RunOrder = runOrder ?? throw new ArgumentNullException(nameof(runOrder));
        if ((ArgumentPassing.Count != Arguments.Count) || (RunOrder.Count != Arguments.Count))
        {
            throw new ArgumentException("A call has one argument, one way of passing it and one place in the " +
                "run order for each parameter.");
        }
    }
}
