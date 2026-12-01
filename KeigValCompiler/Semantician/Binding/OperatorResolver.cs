using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Resolver;
using KeigValCompiler.Semantician.Types;

namespace KeigValCompiler.Semantician.Binding;

/* Finds the operator a unary or binary operator runs, as C# does (§12.4.4, §12.4.5). The user-defined operators of
 * the operands' types come first; only when none applies are the predefined ones the candidates, which are the
 * standard library's builtin operators on its built-in types and the string operators it writes in KGVL
 * (WellKnownMember), standing in for C#'s, and those the language gives every enum, delegate and reference type,
 * and every Nullable compared with null, each with its lifted form where C# has one. Overload resolution chooses
 * among the candidates. */
internal sealed class OperatorResolver
{
    // Private fields.
    private readonly PackResolutionContext _context;
    private readonly ConversionClassifier _conversions;
    private readonly OverloadResolver _overloads;

    /* The library's builtin operators of each kind, with their lifted forms, read when first needed. */
    private readonly Dictionary<OverloadableOperator, List<OperatorCandidate>> _libraryOperators = new();


    // Constructors.
    internal OperatorResolver(PackResolutionContext context, ConversionClassifier conversions,
        OverloadResolver overloads)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _conversions = conversions ?? throw new ArgumentNullException(nameof(conversions));
        _overloads = overloads ?? throw new ArgumentNullException(nameof(overloads));
    }


    // Internal methods.
    internal OverloadResult<OperatorCandidate> ResolveUnary(OverloadableOperator unaryOperator,
        BoundExpression operand)
    {
        ArgumentNullException.ThrowIfNull(operand, nameof(operand));

        BoundExpression[] Operands = new[] { operand };
        List<OperatorCandidate> UserDefined = GetUserDefinedCandidates(unaryOperator, Operands);
        if (UserDefined.Count > 0)
        {
            return Resolve(UserDefined, Operands);
        }

        List<OperatorCandidate> Predefined = new(GetLibraryCandidates(unaryOperator));
        AddEnumerationCandidates(Predefined, unaryOperator, Operands);
        return Resolve(Predefined, Operands);
    }

    internal OverloadResult<OperatorCandidate> ResolveBinary(OverloadableOperator binaryOperator,
        BoundExpression left,
        BoundExpression right)
    {
        ArgumentNullException.ThrowIfNull(left, nameof(left));
        ArgumentNullException.ThrowIfNull(right, nameof(right));

        BoundExpression[] Operands = new[] { left, right };
        List<OperatorCandidate> UserDefined = GetUserDefinedCandidates(binaryOperator, Operands);
        if (UserDefined.Count > 0)
        {
            return Resolve(UserDefined, Operands);
        }

        List<OperatorCandidate> Predefined = new(GetLibraryCandidates(binaryOperator));
        AddEnumerationCandidates(Predefined, binaryOperator, Operands);
        AddDelegateCandidates(Predefined, binaryOperator, Operands);
        AddReferenceEqualityCandidate(Predefined, binaryOperator, left, right);
        OverloadResult<OperatorCandidate> Result = Resolve(Predefined, Operands);
        if ((Result.Applicable.Count == 0) && (GetNullableEquality(binaryOperator, left, right) is OperatorCandidate
            NullableEquality))
        {
            return Resolve(new List<OperatorCandidate> { NullableEquality }, Operands);
        }
        return Result;
    }


    // Internal static methods.
    /* Whether an operator the library declares is one of C#'s predefined operators, rather than one its type
     * declares for itself: a builtin one of a type standing for one of C#'s built-in types, or one of string's,
     * which the library writes in KGVL. A builtin operator of another type, as text components' "+", is that
     * type's own, which the compiler implements. */
    internal static bool IsPredefined(PackFunction function, BuiltInTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        ArgumentNullException.ThrowIfNull(registry, nameof(registry));

        return (function.WellKnown != null) || (function.HasModifier(PackMemberModifiers.BuiltIn)
            && (MemberRelations.GetHoldingMember(function) is PackMember Holder)
            && (registry.GetLibraryType(Holder) is LibraryType Type) && LibraryTypes.Predefined.Contains(Type));
    }

    /* Equality and the ordering comparisons. */
    internal static bool IsComparison(OverloadableOperator kind)
    {
        return kind is OverloadableOperator.Equals or OverloadableOperator.NotEquals
            or OverloadableOperator.LessThan or OverloadableOperator.LargerThan
            or OverloadableOperator.LessThanOrEqual or OverloadableOperator.LargerOrEqual;
    }


    // Private static methods.
    private static bool IsNullLiteral(BoundExpression value)
    {
        return (value.Type == null) && (value.ConstantValue?.Kind == ConstantValueKind.Null);
    }


    // Private methods.
    private OverloadResult<OperatorCandidate> Resolve(List<OperatorCandidate> candidates, BoundExpression[] operands)
    {
        return _overloads.Resolve(candidates, candidate => candidate.ParameterTypes, operands);
    }

    /* C#'s user-defined operators (§12.4.6): for each operand's type, or a Nullable's value type, the operators of
     * the kind it declares, with their lifted forms, which apply; when none of its own applies, those of the class
     * it derives from, and so on up. A generic parameter offers its effective base class's, and the static ones of
     * the interfaces it is constrained to. Builtin and well-known operators are none of them: they are C#'s
     * predefined ones. */
    private List<OperatorCandidate> GetUserDefinedCandidates(OverloadableOperator kind, BoundExpression[] operands)
    {
        List<OperatorCandidate> Found = new();
        foreach (BoundExpression Operand in operands.Where(operand => operand.Type != null))
        {
            SemanticType Type = _conversions.GetNullableUnderlying(Operand.Type!) ?? Operand.Type!;
            foreach (IReadOnlyList<DeclaredType> Holders in GetOperatorHolders(Type))
            {
                List<OperatorCandidate> Declared = Holders.SelectMany(holder => GetDeclaredCandidates(holder, kind,
                    false)).ToList();
                IReadOnlyList<OperatorCandidate> Applicable = Resolve(Declared, operands).Applicable;
                if (Applicable.Count > 0)
                {
                    Found.AddRange(Applicable.Where(candidate => !Found.Any(other
                        => (other.Method == candidate.Method) && (other.IsLifted == candidate.IsLifted))));
                    break;
                }
            }
        }
        return Found;
    }

    /* The types whose operators a type offers, a level at a time: a class or structure, then each class it derives
     * from in turn; for a generic parameter, its effective base class with the interfaces it is constrained to,
     * then the classes that base derives from. */
    private IEnumerable<IReadOnlyList<DeclaredType>> GetOperatorHolders(SemanticType type)
    {
        GenericParameterType? Parameter = type as GenericParameterType;
        DeclaredType? Declared = (Parameter != null) ? _conversions.GetEffectiveBaseClass(Parameter)
            : type as DeclaredType;

        List<DeclaredType> First = new();
        if ((Declared != null) && (Declared.Declaration is PackClass or PackStruct))
        {
            First.Add(Declared);
        }
        if (Parameter != null)
        {
            First.AddRange(_conversions.GetConstraintInterfaces(Parameter, true));
        }
        yield return First;

        if ((Declared != null) && (Declared.Declaration is PackClass))
        {
            foreach (DeclaredType BaseClass in _context.Hierarchy.GetBaseClasses(Declared))
            {
                yield return new[] { BaseClass };
            }
        }
    }

    /* The operators of a kind a type declares, as the type is seen there, each followed by its lifted form when it
     * has one: the user-defined ones, or the library's predefined ones, as asked. */
    private IEnumerable<OperatorCandidate> GetDeclaredCandidates(DeclaredType holder, OverloadableOperator kind,
        bool isPredefined)
    {
        if (holder.Declaration is not IOperatorOverloadHolder OperatorHolder)
        {
            yield break;
        }

        TypeSubstitution Substitution = TypeSubstitution.Of(holder);
        foreach (OperatorOverload Overload in OperatorHolder.OperatorOverloads[kind])
        {
            if (IsPredefined(Overload.Function, _context.Registry) != isPredefined)
            {
                continue;
            }
            OperatorCandidate? Candidate = ReadCandidate(Overload.Function, kind, Substitution);
            if (Candidate == null)
            {
                continue;
            }
            yield return Candidate;
            if (Lift(Candidate) is OperatorCandidate Lifted)
            {
                yield return Lifted;
            }
        }
    }

    /* An operator as a candidate, its types as the type declaring it is seen; none when a type did not resolve,
     * which has been reported. */
    private OperatorCandidate? ReadCandidate(PackFunction method, OverloadableOperator kind,
        TypeSubstitution substitution)
    {
        List<SemanticType> Parameters = new();
        foreach (FunctionParameter Parameter in method.Parameters)
        {
            SemanticType? Type = (Parameter.Type == null) ? null
                : _context.TypeReader.Read(Parameter.Type)?.Substitute(substitution);
            if (Type == null)
            {
                return null;
            }
            Parameters.Add(Type);
        }

        SemanticType? Return = (method.ReturnType == null) ? null
            : _context.TypeReader.Read(method.ReturnType)?.Substitute(substitution);
        return (Return == null) ? null : new(kind, OperatorSource.Declared, method, Parameters, Return, false);
    }

    /* C#'s lifted form of an operator between value types which are not Nullables (§12.4.8): it takes their
     * Nullables and gives the Nullable of what it gives, but for a comparison giving bool, which gives bool. */
    private OperatorCandidate? Lift(OperatorCandidate candidate)
    {
        bool IsComparisonToBoolean = IsComparison(candidate.Operator)
            && NumericTypes.IsLibraryType(candidate.ReturnType, LibraryTypes.Boolean);
        if (!candidate.ParameterTypes.All(_conversions.IsNonNullableValueType)
            || !_conversions.IsNonNullableValueType(candidate.ReturnType)
            || (IsComparison(candidate.Operator) && !IsComparisonToBoolean))
        {
            return null;
        }

        List<SemanticType> Parameters = new();
        foreach (SemanticType Parameter in candidate.ParameterTypes)
        {
            if (_context.TypeReader.ReadKnownType(LibraryTypes.Nullable, Parameter) is not SemanticType Lifted)
            {
                return null;
            }
            Parameters.Add(Lifted);
        }
        SemanticType? Return = IsComparisonToBoolean ? candidate.ReturnType
            : _context.TypeReader.ReadKnownType(LibraryTypes.Nullable, candidate.ReturnType);
        return (Return == null) ? null
            : candidate with { ParameterTypes = Parameters, ReturnType = Return, IsLifted = true };
    }

    /* C#'s predefined operators of a kind, which are the library's builtin operators on its built-in types, with
     * their lifted forms, and string's operators (IsPredefined). */
    private List<OperatorCandidate> GetLibraryCandidates(OverloadableOperator kind)
    {
        if (_libraryOperators.TryGetValue(kind, out List<OperatorCandidate>? Known))
        {
            return Known;
        }

        List<OperatorCandidate> Candidates = new();
        foreach (LibraryType Type in LibraryTypes.Predefined)
        {
            if (_context.Registry.GetDeclaredType(Type) is PackMember Declaration)
            {
                Candidates.AddRange(GetDeclaredCandidates(_context.TypeReader.GetInstanceType(Declaration), kind,
                    true));
            }
        }
        _libraryOperators.Add(kind, Candidates);
        return Candidates;
    }

    /* The operators C# gives every enum E, whose values are of U, here always int (§12.10.6, §12.11.6, §12.12.6):
     * E + U and U + E giving E, E - E giving U and E - U giving E, &, | and ^ between two E, ~E, ++ and --, and the
     * comparisons between two E; for the enums the operands are, or are Nullables of, with their lifted forms. */
    private void AddEnumerationCandidates(List<OperatorCandidate> candidates, OverloadableOperator kind,
        BoundExpression[] operands)
    {
        SemanticType Integer = GetLibraryType(LibraryTypes.Int32);
        SemanticType Boolean = GetLibraryType(LibraryTypes.Boolean);
        IEnumerable<SemanticType> Enums = operands.Where(operand => operand.Type != null)
            .Select(operand => _conversions.GetNullableUnderlying(operand.Type!) ?? operand.Type!)
            .Where(type => type is DeclaredType { Declaration: PackEnumeration }).Distinct();
        foreach (SemanticType Enum in Enums)
        {
            (SemanticType[] Parameters, SemanticType Return)[] Forms = kind switch
            {
                OverloadableOperator.Addition => new[] { (new[] { Enum, Integer }, Enum),
                    (new[] { Integer, Enum }, Enum) },
                OverloadableOperator.Subtraction => new[] { (new[] { Enum, Enum }, Integer),
                    (new[] { Enum, Integer }, Enum) },
                OverloadableOperator.BitwiseAnd or OverloadableOperator.BitwiseOr or OverloadableOperator.BitwiseXor
                    => new[] { (new[] { Enum, Enum }, Enum) },
                OverloadableOperator.BitwiseComplement or OverloadableOperator.Increment
                    or OverloadableOperator.Decrement => new[] { (new[] { Enum }, Enum) },
                _ when IsComparison(kind) => new[] { (new[] { Enum, Enum }, Boolean) },
                _ => Array.Empty<(SemanticType[], SemanticType)>()
            };
            foreach ((SemanticType[] Parameters, SemanticType Return) in Forms)
            {
                AddWithLiftedForm(candidates, new(kind, OperatorSource.Enumeration, null, Parameters, Return, false));
            }
        }
    }

    /* The operators C# gives every delegate type D (§12.10.5, §12.12.9): D + D and D - D, combining and removing,
     * and D == D and D != D; for the delegate types the operands are. */
    private void AddDelegateCandidates(List<OperatorCandidate> candidates, OverloadableOperator kind,
        BoundExpression[] operands)
    {
        bool IsDelegateOperator = kind is OverloadableOperator.Addition or OverloadableOperator.Subtraction
            or OverloadableOperator.Equals or OverloadableOperator.NotEquals;
        if (!IsDelegateOperator)
        {
            return;
        }

        SemanticType Boolean = GetLibraryType(LibraryTypes.Boolean);
        foreach (DeclaredType Delegate in operands.Select(operand => operand.Type).OfType<DeclaredType>()
            .Where(type => type.Declaration is PackDelegate).Distinct())
        {
            SemanticType Return = (kind is OverloadableOperator.Equals or OverloadableOperator.NotEquals) ? Boolean
                : Delegate;
            candidates.Add(new(kind, OperatorSource.Delegate, null, new[] { Delegate, Delegate }, Return, false));
        }
    }

    /* C#'s equality between references (§12.12.7), == and != of two object references: it applies when both
     * operands are references or null, and one's type converts to the other's by an identity or reference
     * conversion, since two of types which do not could never be one object. A generic parameter not known to be a
     * reference type can still be compared with null. A library declaring no object has been reported, and gives
     * no such operator. */
    private void AddReferenceEqualityCandidate(List<OperatorCandidate> candidates, OverloadableOperator kind,
        BoundExpression left, BoundExpression right)
    {
        if ((kind is OverloadableOperator.Equals or OverloadableOperator.NotEquals)
            && IsReferenceComparable(left, right) && (_context.Hierarchy.GetObjectType() is DeclaredType Object))
        {
            candidates.Add(new(kind, OperatorSource.ReferenceEquality, null, new[] { Object, Object },
                GetLibraryType(LibraryTypes.Boolean), false));
        }
    }

    /* A Nullable compared with null by == or !=, which C# allows when nothing else applies, whatever its value type
     * declares (§12.12.10): whether it has a value. Null for anything else. */
    private OperatorCandidate? GetNullableEquality(OverloadableOperator kind, BoundExpression left,
        BoundExpression right)
    {
        BoundExpression? Other = IsNullLiteral(left) ? right : (IsNullLiteral(right) ? left : null);
        if ((kind is not (OverloadableOperator.Equals or OverloadableOperator.NotEquals)) || (Other?.Type == null)
            || (_conversions.GetNullableUnderlying(Other.Type) == null))
        {
            return null;
        }
        return new(kind, OperatorSource.NullableEquality, null, new[] { Other.Type, Other.Type },
            GetLibraryType(LibraryTypes.Boolean), false);
    }

    private bool IsReferenceComparable(BoundExpression left, BoundExpression right)
    {
        bool IsLeftNull = IsNullLiteral(left);
        bool IsRightNull = IsNullLiteral(right);
        if (IsLeftNull || IsRightNull)
        {
            SemanticType? Other = IsLeftNull ? right.Type : left.Type;
            return (Other == null) || _context.Hierarchy.IsReferenceType(Other)
                || ((Other is GenericParameterType) && !_context.Hierarchy.IsValueType(Other));
        }

        /* "default" written alone takes the other operand's type, which has to be a reference type, as in C#: unlike
         * null, it is not compared with a generic parameter not known to be one. */
        bool IsLeftDefault = left is BoundDefault { Type: null };
        bool IsRightDefault = right is BoundDefault { Type: null };
        if (IsLeftDefault || IsRightDefault)
        {
            SemanticType? Other = IsLeftDefault ? right.Type : left.Type;
            return (Other != null) && _context.Hierarchy.IsReferenceType(Other);
        }
        if ((left.Type == null) || (right.Type == null) || !_context.Hierarchy.IsReferenceType(left.Type)
            || !_context.Hierarchy.IsReferenceType(right.Type))
        {
            return false;
        }
        return IsReferenceRelated(left.Type, right.Type) || IsReferenceRelated(right.Type, left.Type);
    }

    private bool IsReferenceRelated(SemanticType from, SemanticType to)
    {
        return _conversions.ClassifyBuiltIn(from, to).Kind is ConversionKind.Identity
            or ConversionKind.ImplicitReference or ConversionKind.ExplicitReference;
    }

    private void AddWithLiftedForm(List<OperatorCandidate> candidates, OperatorCandidate candidate)
    {
        candidates.Add(candidate);
        if (Lift(candidate) is OperatorCandidate Lifted)
        {
            candidates.Add(Lifted);
        }
    }

    private SemanticType GetLibraryType(LibraryType libraryType)
    {
        PackMember? Declaration = _context.Registry.GetDeclaredType(libraryType);
        return (Declaration == null) ? ErrorType.Instance : _context.TypeReader.GetInstanceType(Declaration);
    }
}
