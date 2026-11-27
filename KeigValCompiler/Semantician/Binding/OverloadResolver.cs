using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* C#'s overload resolution (§12.6.4) among candidates whose parameter types are known, each argument passed by
 * value: the applicable candidates are those every argument converts to implicitly, and the best is the one better
 * than every other, by C#'s better function member and better conversion rules, with one rule of KGVL's added (owner,
 * 2026-11-27): an integer type is a better conversion target than decimal, since int does not convert to decimal
 * implicitly, which C#'s own rules count on to prefer int + int for byte + byte. Operators use it as it is; calls,
 * with their generic, params and named forms, are to extend it. */
internal sealed class OverloadResolver
{
    // Private fields.
    private readonly ConversionClassifier _conversions;


    // Constructors.
    internal OverloadResolver(ConversionClassifier conversions)
    {
        _conversions = conversions ?? throw new ArgumentNullException(nameof(conversions));
    }


    // Internal methods.
    /* The candidates every argument converts to implicitly, and the best of them, or none when no single one is
     * better than all the others, which is then ambiguous when more than one applies. */
    internal OverloadResult<T> Resolve<T>(IReadOnlyList<T> candidates,
        Func<T, IReadOnlyList<SemanticType>> getParameterTypes,
        IReadOnlyList<BoundExpression> arguments) where T : class
    {
        ArgumentNullException.ThrowIfNull(candidates, nameof(candidates));
        ArgumentNullException.ThrowIfNull(getParameterTypes, nameof(getParameterTypes));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));

        List<T> Applicable = candidates.Where(candidate => IsApplicable(getParameterTypes(candidate), arguments))
            .ToList();
        T? Best = Applicable.FirstOrDefault(candidate => Applicable.All(other => ReferenceEquals(other, candidate)
            || IsBetter(getParameterTypes(candidate), getParameterTypes(other), arguments)));
        return new(Best, Applicable);
    }

    /* Whether one type is a better target for a conversion than another, as C# says (§12.6.4.7): when it converts
     * to the other implicitly and not the other way, or when it is a signed integer type and the other an unsigned
     * one, or, KGVL's own, when it is an integer type and the other decimal; Nullables of them alike. */
    internal bool IsBetterConversionTarget(SemanticType first, SemanticType second)
    {
        ArgumentNullException.ThrowIfNull(first, nameof(first));
        ArgumentNullException.ThrowIfNull(second, nameof(second));

        bool IsFirstToSecond = _conversions.ClassifyStandardImplicit(first, second).DoesExist;
        bool IsSecondToFirst = _conversions.ClassifyStandardImplicit(second, first).DoesExist;
        if (IsFirstToSecond != IsSecondToFirst)
        {
            return IsFirstToSecond;
        }

        LibraryType? First = NumericTypes.GetLibraryType(_conversions.GetNullableUnderlying(first) ?? first);
        LibraryType? Second = NumericTypes.GetLibraryType(_conversions.GetNullableUnderlying(second) ?? second);
        IntegerFacts? FirstFacts = (First == null) ? null : IntegerFacts.Of(First);
        IntegerFacts? SecondFacts = (Second == null) ? null : IntegerFacts.Of(Second);
        if ((FirstFacts != null) && (SecondFacts != null))
        {
            return FirstFacts.IsSigned && !SecondFacts.IsSigned;
        }
        return (FirstFacts != null) && (Second == LibraryTypes.Decimal);
    }


    // Private methods.
    private bool IsApplicable(IReadOnlyList<SemanticType> parameterTypes, IReadOnlyList<BoundExpression> arguments)
    {
        if (parameterTypes.Count != arguments.Count)
        {
            return false;
        }
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            if (!_conversions.ClassifyImplicit(arguments[Index], parameterTypes[Index]).DoesExist)
            {
                return false;
            }
        }
        return true;
    }

    /* C#'s better function member: no argument's conversion to the first's parameter worse than to the second's,
     * and at least one better. */
    private bool IsBetter(IReadOnlyList<SemanticType> first, IReadOnlyList<SemanticType> second,
        IReadOnlyList<BoundExpression> arguments)
    {
        bool IsAnyBetter = false;
        for (int Index = 0; Index < arguments.Count; Index++)
        {
            if (IsBetterConversion(arguments[Index], second[Index], first[Index]))
            {
                return false;
            }
            IsAnyBetter |= IsBetterConversion(arguments[Index], first[Index], second[Index]);
        }
        return IsAnyBetter;
    }

    /* C#'s better conversion from an expression (§12.6.4.5): to a type it already has, rather than to one it does
     * not, and failing that, to the better conversion target. */
    private bool IsBetterConversion(BoundExpression argument, SemanticType first, SemanticType second)
    {
        if (first.Equals(second))
        {
            return false;
        }
        bool IsFirstExact = first.Equals(argument.Type);
        bool IsSecondExact = second.Equals(argument.Type);
        if (IsFirstExact != IsSecondExact)
        {
            return IsFirstExact;
        }
        return IsBetterConversionTarget(first, second);
    }
}
