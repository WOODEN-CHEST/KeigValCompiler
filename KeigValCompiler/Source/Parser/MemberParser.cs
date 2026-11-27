using KeigValCompiler.Error;
using KeigValCompiler.Semantician;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace KeigValCompiler.Source.Parser;

internal class MemberParser : AbstractParserBase
{
    // Static fields.
    /* A member ends at a semicolon; the closing bracket of the type holding it ends the whole list of
     * members, so it is left alone for the loop reading them to stop on. */
    private static readonly char[] _memberResumeChars = new char[] { KGVL.SEMICOLON };
    private static readonly char[] _memberTerminatorChars = new char[] { KGVL.CLOSE_CURLY_BRACKET };

    /* Enum constants are separated by commas rather than ended by semicolons. */
    private static readonly char[] _enumResumeChars = new char[] { KGVL.COMMA };
    private static readonly char[] _enumTerminatorChars = new char[] { KGVL.CLOSE_CURLY_BRACKET };

    /* Every operator which can be overloaded, by its spelling. "+" and "-" are listed as binary here,
     * since their spelling alone cannot say which they are. */
    private static readonly Dictionary<string, OverloadableOperator> _overloadableOperators = new()
    {
        { KGVL.OPERATOR_ADD, OverloadableOperator.Addition },
        { KGVL.OPERATOR_SUBTRACT, OverloadableOperator.Subtraction },
        { KGVL.OPERATOR_MULTIPLY, OverloadableOperator.Multiplication },
        { KGVL.OPERATOR_DIVIDE, OverloadableOperator.Division },
        { KGVL.OPERATOR_MODULO, OverloadableOperator.Modulo },
        { KGVL.OPERATOR_NOT, OverloadableOperator.LogicalNot },
        { KGVL.OPERATOR_BITWISE_COMPLEMENT, OverloadableOperator.BitwiseComplement },
        { KGVL.OPERATOR_INCREMENT, OverloadableOperator.Increment },
        { KGVL.OPERATOR_DECREMENT, OverloadableOperator.Decrement },
        { KGVL.OPERATOR_BITWISE_AND, OverloadableOperator.BitwiseAnd },
        { KGVL.OPERATOR_BITWISE_OR, OverloadableOperator.BitwiseOr },
        { KGVL.OPERATOR_BITWISE_XOR, OverloadableOperator.BitwiseXor },
        { KGVL.OPERATOR_LEFT_SHIFT, OverloadableOperator.LeftShift },
        { KGVL.OPERATOR_RIGHT_SHIFT, OverloadableOperator.RightShift },
        { KGVL.OPERATOR_UNSIGNED_RIGHT_SHIFT, OverloadableOperator.UnsignedRightShift },
        { KGVL.OPERATOR_EQUALS, OverloadableOperator.Equals },
        { KGVL.OPERATOR_NOT_EQUALS, OverloadableOperator.NotEquals },
        { KGVL.OPERATOR_LARGER_THAN, OverloadableOperator.LargerThan },
        { KGVL.OPERATOR_LESS_THAN, OverloadableOperator.LessThan },
        { KGVL.OPERATOR_LARGER_OR_EQUAL, OverloadableOperator.LargerOrEqual },
        { KGVL.OPERATOR_LESS_OR_EQUAL, OverloadableOperator.LessThanOrEqual }
    };

    /* Taken from the spellings above, so that reading an operator stops exactly where an
     * overloadable spelling could no longer continue. */
    private static readonly HashSet<char> _overloadableOperatorChars = _overloadableOperators.Keys
        .SelectMany(spelling => spelling).ToHashSet();


    // Private fields
    private readonly StatementParser _statementParser;


    // Constructors.
    public MemberParser(PackParsingContext context) : base(context)
    {
        _statementParser = new(context);
    }


    // Methods.
    /* Every member is read through here, so each one, a type included, is a level deeper than what holds it. */
    internal void ParseMember(object memberHolder, string memberHolderTypeName, string memberHolderName)
    {
        using NestingLevel Level = Parser.Nesting.Enter();
        PackMemberModifiers Modifiers = ParseMemberModifiers(memberHolderTypeName, memberHolderName);
        ErrorCreateOptions ExpectedMemberError = ErrorCreator.ExpectedMember.CreateOptions(memberHolderTypeName);
        Parser.SkipUntilNonWhitespace(ExpectedMemberError);
        int StartParserIndex = Parser.DataIndex;
        TypeTargetIdentifier TypeTarget = Parser.ReadTypeTargetIdentifier(ExpectedMemberError);

        string FirstSegment = (TypeTarget.Qualifier == null)
            ? TypeTarget.MainTarget.SourceCodeName : string.Empty;

        /* "record" is read as a modifier, so a record names what it is, as "record class" or "record struct",
         * or is a record class with only "record" written, its name having been read here. */
        bool IsRecord = (Modifiers & PackMemberModifiers.Record) != PackMemberModifiers.None;
        if (FirstSegment == KGVL.KEYWORD_CLASS)
        {
            ParseClass(memberHolder, Modifiers);
        }
        else if (FirstSegment == KGVL.KEYWORD_STRUCT)
        {
            ParseStruct(memberHolder, Modifiers);
        }
        else if (IsRecord)
        {
            Parser.DataIndex = StartParserIndex;
            ParseClass(memberHolder, Modifiers);
        }
        else if (FirstSegment == KGVL.KEYWORD_DELEGATGE)
        {
            ParseDelegate(memberHolder, memberHolderTypeName, Modifiers);
        }
        else if (FirstSegment == KGVL.KEYWORD_INTERFACE)
        {
            ParseInterface(memberHolder, Modifiers);
        }
        else if (FirstSegment == KGVL.KEYWORD_EVENT)
        {
            ParseEvent(memberHolder, memberHolderName, Modifiers);
        }
        else if (FirstSegment == KGVL.KEYWORD_ENUM)
        {
            ParseEnumeration(memberHolder, memberHolderTypeName, Modifiers);
        }
        else
        {
            Parser.DataIndex = StartParserIndex;
            ParseReturnTypedMember(memberHolder, memberHolderTypeName, memberHolderName, Modifiers);
        }
    }


    // Private methods.
    private PackMemberModifiers CombineModifier(PackMemberModifiers appliedModifiers, PackMemberModifiers newModifier)
    {
        if ((appliedModifiers & newModifier) != PackMemberModifiers.None)
        {
            AddError(ErrorCreator.DuplicateModifiers.CreateOptions(ModifierKeywords.GetKeyword(newModifier)));
        }

        appliedModifiers |= newModifier;

        return appliedModifiers;
    }

    private PackMemberModifiers StringToModifier(string modifierName)
    {
        return (modifierName == KGVL.KEYWORD_BUILTIN) ? ReadBuiltInModifier()
            : ModifierKeywords.GetModifier(modifierName);
    }

    /* Only the standard library's own files may mark what the compiler implements itself. Anywhere
     * else, writing the modifier down is what is not allowed, not the modifier itself, so the parser
     * knows exactly where it is and carries on with the modifier that the keyword names. */
    private PackMemberModifiers ReadBuiltInModifier()
    {
        if (!SourceFile.IsLibraryFile)
        {
            AddError(ErrorCreator.ReservedKeywordBuiltIn.CreateOptions());
        }
        return PackMemberModifiers.BuiltIn;
    }

    private PackMemberModifiers ParseMemberModifiers(string memberTypeName, string memberName)
    {
        PackMemberModifiers Modifiers = PackMemberModifiers.None;

        while (true)
        {
            int StartParserIndex = Parser.DataIndex;
            Parser.SkipUntilNonWhitespace(ErrorCreator.ExpectedMemberModifierOrKeyword.CreateOptions(
                memberTypeName, memberTypeName));
            string Word = Parser.ReadIdentifier(null);
            PackMemberModifiers NewModifier = StringToModifier(Word);

            if (NewModifier != PackMemberModifiers.None)
            {
                Modifiers = CombineModifier(Modifiers, NewModifier);
                continue;
            }

            Parser.DataIndex = StartParserIndex;
            return Modifiers;
        }
    }

    private Identifier ParseMemberSelfIdentifier(string typeName)
    {
        ErrorCreateOptions ErrorOptions = ErrorCreator.ExpectedTypeMemberIdentifier.CreateOptions(typeName);
        Parser.SkipUntilNonWhitespace(ErrorOptions);
        return new(Parser.ReadIdentifier(ErrorOptions));
    }

    private TypeTargetIdentifier? ParseReturnType(string holderTypeName)
    {
        ErrorCreateOptions ErrorOptions = ErrorCreator.ExpectedReturnTypeIdentifier.CreateOptions(holderTypeName);
        Parser.SkipUntilNonWhitespace(ErrorOptions);
        TypeTargetIdentifier Name = Parser.ReadTypeTargetIdentifier(ErrorOptions);

        if ((Name.Qualifier == null) && (Name.MainTarget.SourceCodeName == KGVL.KEYWORD_VOID))
        {
            if (Name.TypeArguments.Length > 0)
            {
                AddError(ErrorCreator.VoidCantHaveGenericArguments.CreateOptions());
            }
            return null;
        }

        return Name;
    }

    private ErrorCreateOptions GetExtendableTypeWrongStartExceptionMessage(PackMember member,
        bool isRecord,
        bool isGenericsHolder,
        string typeName)
    {
        string Name = member.SelfIdentifier.SourceCodeName;
        if (isRecord)
        {
            return ErrorCreator.ExpectedRecordPrimaryConstructorOrBodyOrConstraints.CreateOptions(Name);
        }
        if (isGenericsHolder)
        {
            return ErrorCreator.ExpectedBodyOrExtensionOrConstraints.CreateOptions(typeName, Name);
        }
        return ErrorCreator.ExpectedBodyOrExtension.CreateOptions(typeName, Name);
    }

    /* Null when the record has no parameter list, and so no primary constructor. A record class and a record
     * structure have one alike. */
    private PackConstructor? ParseRecordPrimaryConstructor<T>(T record, string recordKindName)
        where T : PackMember, IPackFunctionHolder, IGenericParameterHolder
    {
        string RecordName = record.SelfIdentifier.SourceCodeName;
        bool IsGenericsHolder = record.GenericParameters.Count > 0;

        Parser.SkipUntilNonWhitespace(GetRecordPrimaryConstructorErrorMessage(RecordName, IsGenericsHolder));

        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            return null;
        }

        Parser.IncrementDataIndex();
        Parser.SkipUntilNonWhitespace(ErrorCreator.ExpectedRecordPrimaryConstructorParameters
            .CreateOptions(RecordName));

        /* Public, as a record's primary constructor is in C#. */
        PackConstructor Constructor = new(new(RecordName), SourceFile)
        {
            Modifiers = PackMemberModifiers.Public,
            SourceFileOrigin = new(Parser.Line),
            IsPrimary = true
        };
        Constructor.Parameters.SetFrom(ParseFunctionParameters(RecordName, recordKindName,
            KGVL.CLOSE_PARENTHESIS));

        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_PARENTHESIS)
        {
            /* Technically impossible case due to ParseFunctionParameters already throwing an exception, but
            * I'll keep it if the behavior changes, just in case. */
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedRecordPrimaryConstructorEnd
                .CreateOptions(RecordName)); 
        }

        record.AddFunction(Constructor);
        Parser.IncrementDataIndex();
        return Constructor;
    }
    
    private ErrorCreateOptions GetRecordPrimaryConstructorErrorMessage(string recordName, bool isGenericsHolder)
    {
        if (isGenericsHolder)
        {
            return ErrorCreator.ExpectedRecordPrimaryConstructorOrBodyOrConstraints.CreateOptions(recordName);
        }
        return ErrorCreator.ExpectedRecordPrimaryConstructorOrBody.CreateOptions(recordName);
    }

    private ErrorCreateOptions GetExtendableTypeEOFErrorMessage(string memberName,
        string memberTypeName,
        bool isGenericsHolder)
    {
        if (isGenericsHolder)
        {
            return ErrorCreator.ExpectedBodyOrExtensionOrConstraints.CreateOptions(memberTypeName, memberName);
        }
        return ErrorCreator.ExpectedBodyOrExtension.CreateOptions(memberTypeName, memberName);
    }

    private ErrorCreateOptions GetExpectedExtendableBodyStart(bool isRecord, string memberTypeName, string memberName)
    {
        if (isRecord)
        {
            return ErrorCreator.ExpectedRecordBodyStartOrEnd.CreateOptions(memberName);
        }
        return ErrorCreator.ExpectedMemberBodyStart.CreateOptions(memberTypeName, memberName);
    }

    private void ParseClass(object parentObject, PackMemberModifiers modifiers)
    {
        bool IsRecord = (modifiers & PackMemberModifiers.Record) != PackMemberModifiers.None;
        ParseExtendableType(parentObject,
            IsRecord ? KGVL.NAME_RECORD_CLASS : KGVL.NAME_CLASS,
            modifiers,
            KGVL.NAME_CLASS,
            (identifier) => new PackClass(identifier, SourceFile),
            (type, holder) => holder.AddClass(type));
    }

    private void ParseStruct(object parentObject, PackMemberModifiers modifiers)
    {
        bool IsRecord = (modifiers & PackMemberModifiers.Record) != PackMemberModifiers.None;
        ParseExtendableType(parentObject,
            IsRecord ? KGVL.NAME_RECORD_STRUCT : KGVL.NAME_STRUCT,
            modifiers, 
            KGVL.NAME_STRUCT,
            (identifier) => new PackStruct(identifier, SourceFile),
            (type, holder) => holder.AddStruct(type));
    }

    private void ParseInterface(object parentObject, PackMemberModifiers modifiers)
    {
        ParseExtendableType(parentObject,
            KGVL.NAME_INTERFACE,
            modifiers,
            KGVL.NAME_INTERFACE,
            (identifier) => new PackInterface(identifier, SourceFile),
            (type, holder) => holder.AddInterface(type));
    }

    /* This insane function disparately needs to be broken down. */
    private void ParseExtendableType<T>(object parentObject,
        string parentObjectTypeName,
        PackMemberModifiers modifiers,
        string typeName,
        Func<Identifier, T> typeConstructor,
        Action<T, IPackTypeHolder> addFunction) where T : PackMember
    {
        if (parentObject is not IPackTypeHolder TypeHolder)
        {
            throw CreateInvalidHolderException(parentObject, parentObjectTypeName, typeName);
        }

        Identifier Name = ParseMemberSelfIdentifier(typeName);
        SourceFileOrigin Origin = new(Parser.Line);
        T CreatedType = typeConstructor.Invoke(Name);
        CreatedType.Modifiers = modifiers;
        CreatedType.SourceFileOrigin = Origin;
        addFunction.Invoke(CreatedType, TypeHolder);

        IGenericParameterHolder? GenericsHolder = CreatedType as IGenericParameterHolder;
        if (GenericsHolder != null)
        {
            Parser.SkipUntilNonWhitespace(ErrorCreator.ExpectedGenericParamsOrExtension
                .CreateOptions(typeName, Name.SourceCodeName));
            ParseGenericParameters(Name.SourceCodeName, typeName, GenericsHolder.GenericParameters);
        }

        bool IsRecord = (modifiers & PackMemberModifiers.Record) != PackMemberModifiers.None;
        bool HasGenerics = (GenericsHolder != null) && (GenericsHolder.GenericParameters.Count > 0);
        Parser.SkipUntilNonWhitespace(GetExtendableTypeWrongStartExceptionMessage(
            CreatedType, IsRecord, HasGenerics, typeName));
        string KindName = Utils.MemberHolderToString(CreatedType);
        PackConstructor? PrimaryConstructor = (IsRecord ? CreatedType : null) switch
        {
            PackClass RecordClass => ParseRecordPrimaryConstructor(RecordClass, KindName),
            PackStruct RecordStruct => ParseRecordPrimaryConstructor(RecordStruct, KindName),
            _ => null
        };

        Parser.SkipUntilNonWhitespace(GetExtendableTypeEOFErrorMessage(Name.SourceCodeName, typeName, HasGenerics));
        ParseMemberExtensions((IPackMemberExtender)CreatedType, KindName,
            CreatedType.SelfIdentifier.SourceCodeName, PrimaryConstructor);
        if (GenericsHolder != null)
        {
            ParseGenericConstraints(Name.SourceCodeName, typeName, GenericsHolder.GenericParameters);
        }

        Parser.SkipUntilNonWhitespace(GetExpectedExtendableBodyStart(IsRecord, typeName, Name.SourceCodeName));
        if (IsRecord && (Parser.GetCharAtDataIndex() == KGVL.SEMICOLON))
        {
            Parser.IncrementDataIndex();
            return;
        }
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser,
                GetExpectedExtendableBodyStart(IsRecord, typeName, Name.SourceCodeName));
        }

        Parser.IncrementDataIndex();

        while (Parser.SkipUntilNonWhitespace(ErrorCreator.EOFWhileParsingMembers
            .CreateOptions(typeName, CreatedType.SelfIdentifier.SourceCodeName))
            && (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET)
            && Parser.IsMoreDataAvailable)
        {
            try
            {
                ParseMember(CreatedType, typeName, Name.SourceCodeName);
            }
            catch (SourceFileReadException e)
            {
                if (!RecoverFromError(e, _memberResumeChars, _memberTerminatorChars))
                {
                    break;
                }
            }
        }

        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedCurlyTypeEnd
                .CreateOptions(typeName, CreatedType.SelfIdentifier.SourceCodeName));
        }
        Parser.IncrementDataIndex();
    }

    private char[] GetExtendableTypeLimitChars(bool isRecord)
    {
        List<char> Chars = new()
        {
            KGVL.OPEN_CURLY_BRACKET
        };

        if (isRecord)
        {
            Chars.Add(KGVL.SEMICOLON);
        }

        return Chars.ToArray();
    }

    private void ParseDelegate(object parentObject, string parentObjectTypeName, PackMemberModifiers modifiers)
    {
        if (parentObject is not IPackTypeHolder DelegateHolder)
        {
            throw CreateInvalidHolderException(parentObject, parentObjectTypeName, KGVL.NAME_DELEGATE);
        }
        
        TypeTargetIdentifier? ReturnType = ParseReturnType(KGVL.NAME_DELEGATE);
        Identifier Name = ParseMemberSelfIdentifier(KGVL.NAME_DELEGATE);
        SourceFileOrigin Origin = new(Parser.Line);
        PackDelegate Delegate = new(Name, ReturnType, SourceFile)
        {
            Modifiers = modifiers,
            SourceFileOrigin = Origin,
        };

        Parser.SkipUntilNonWhitespace(null);
        ParseGenericParameters(Name.SourceCodeName, KGVL.NAME_DELEGATE, Delegate.GenericParameters);

        ErrorCreateOptions ParamError = ErrorCreator.ExpectedDelegateParamList.CreateOptions(Name.SourceCodeName);
        Parser.SkipUntilNonWhitespace(ParamError);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ParamError);
        }
        Parser.IncrementDataIndex();
        FunctionParameterCollection FunctionParameters = ParseFunctionParameters(
            Name.SourceCodeName, KGVL.NAME_DELEGATE, KGVL.CLOSE_PARENTHESIS);
        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser,
                ErrorCreator.ExpectedDelegateParamListEnd.CreateOptions(Name.SourceCodeName));
        }
        Parser.IncrementDataIndex();

        Parser.SkipUntilNonWhitespace(null);
        ParseGenericConstraints(Name.SourceCodeName, KGVL.NAME_DELEGATE, Delegate.GenericParameters);

        ErrorCreateOptions EndError = ErrorCreator.ExpectedDelegateDefinitionEnd.CreateOptions(Name.SourceCodeName);
        Parser.SkipUntilNonWhitespace(EndError);
        if (Parser.GetCharAtDataIndex() != KGVL.SEMICOLON)
        {
            throw new SourceFileReadException(Parser, EndError);
        }
        Parser.IncrementDataIndex();

        DelegateHolder.AddDelegate(Delegate);
        Delegate.Parameters.SetFrom(FunctionParameters);
    }

    private void ParseEvent(object parentObject, string parentObjectTypeName, PackMemberModifiers modifiers)
    {
        if (parentObject is not IPackEventHolder EventHolder)
        {
            throw CreateInvalidHolderException(parentObject, parentObjectTypeName, KGVL.NAME_EVENT);
        }

        ErrorCreateOptions ExpectedDelegateError = ErrorCreator.ExpectedEventDelegateType.CreateOptions();
        Parser.SkipUntilNonWhitespace(ExpectedDelegateError);
        TypeTargetIdentifier EventDelegateType = Parser.ReadTypeTargetIdentifier(ExpectedDelegateError);
        Identifier Name = ParseMemberSelfIdentifier(KGVL.NAME_EVENT);

        ErrorCreateOptions ExpectedEndError = ErrorCreator.ExpectedEventEnd.CreateOptions(Name.SourceCodeName);
        Parser.SkipUntilNonWhitespace(ExpectedEndError);
        if (Parser.GetCharAtDataIndex() != KGVL.SEMICOLON)
        {
            throw new SourceFileReadException(Parser, ExpectedEndError);
        }
        Parser.IncrementDataIndex();

        EventHolder.AddEvent(new PackEvent(Name, EventDelegateType, SourceFile)
        {
            Modifiers = modifiers,
            SourceFileOrigin = new(Parser.Line)
        });
    }

    private void ParseEnumeration(object parentObject, string holderTypeName, PackMemberModifiers modifiers)
    {
        if (parentObject is not IPackTypeHolder EnumHolder)
        {
            throw CreateInvalidHolderException(parentObject, holderTypeName, KGVL.NAME_ENUM);
        }

        Identifier Name = ParseMemberSelfIdentifier(KGVL.NAME_ENUM);
        SourceFileOrigin Origin = new(Parser.Line);
        PackEnumeration Enum = new(Name, SourceFile)
        {
            Modifiers = modifiers,
            SourceFileOrigin = Origin,
        };
        EnumHolder.AddEnum(Enum);

        ErrorCreateOptions BodyStartError = ErrorCreator.ExpectedEnumBodyStart.CreateOptions(Name.SourceCodeName);

        Parser.SkipUntilNonWhitespace(BodyStartError);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser, BodyStartError);
        }
        Parser.IncrementDataIndex();
        ParseEnumValues(Enum);
        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser,
                ErrorCreator.ExpectedEnumBodyEnd.CreateOptions(Name.SourceCodeName));
        }
        Parser.IncrementDataIndex();
    }

    private void ParseEnumValues(PackEnumeration enumeration)
    {
        string EnumName = enumeration.SelfIdentifier.SourceCodeName;

        ErrorCreateOptions ConstantOrEndError = ErrorCreator.ExpectedEnumConstantOrEnd.CreateOptions(EnumName);
        ErrorCreateOptions ExpectedConstantError = ErrorCreator.ExpectedEnumConstant.CreateOptions(EnumName);

        Parser.SkipUntilNonWhitespace(ConstantOrEndError);
        bool IsValueExpected = Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET;
        while (IsValueExpected)
        {
            try
            {
                ParseEnumValue(enumeration, EnumName);
            }
            catch (SourceFileReadException e)
            {
                if (!RecoverFromError(e, _enumResumeChars, _enumTerminatorChars))
                {
                    return;
                }

                /* Recovery either ate the comma before the next constant or stopped on the enum's
                 * closing bracket, so whether another constant follows is decided by what is there now. */
                Parser.SkipUntilNonWhitespace(null);
                IsValueExpected = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex());
                continue;
            }

            Parser.SkipUntilNonWhitespace(ConstantOrEndError);
            IsValueExpected = Parser.GetCharAtDataIndex() == KGVL.COMMA;
            if (IsValueExpected)
            {
                Parser.IncrementDataIndex();
                Parser.SkipUntilNonWhitespace(ExpectedConstantError);
            }
        }
    }

    /* A value is kept as the expression written for it rather than as a number: it may be any constant
     * expression, such as -1 or 1 << 4 or another constant's name, and the names in it can only be
     * looked up once the whole pack is known. */
    private void ParseEnumValue(PackEnumeration enumeration, string enumName)
    {
        if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()) && (enumeration.ConstantCount > 0))
        {
            throw new SourceFileReadException(Parser, ErrorCreator.UnexpctedEnumNonConstantValue
                .CreateOptions(enumName));
        }

        ErrorCreateOptions ExpectedConstantError = ErrorCreator.ExpectedEnumConstant.CreateOptions(enumName);
        SourceFileOrigin Origin = new(Parser.Line);
        string ConstantName = Parser.ReadIdentifier(ExpectedConstantError);
        ErrorCreateOptions AssignmentOrNextOrEndError = ErrorCreator.ExpectedEnumAssignmentOrNextOrEnd
            .CreateOptions(ConstantName, enumName);

        Parser.SkipUntilNonWhitespace(AssignmentOrNextOrEndError);

        Statement? ValueExpression = null;
        if (Parser.GetCharAtDataIndex() == KGVL.ASSIGNMENT_OPERATOR)
        {
            ErrorCreateOptions ExpectedValueError = ErrorCreator.ExpectedEnumConstantValue.CreateOptions(ConstantName);
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(ExpectedValueError);

            /* A '=' with nothing after it gets the enum's own message, rather than the expression
             * parser's general one about a missing value. */
            char Character = Parser.GetCharAtDataIndex();
            if ((Character == KGVL.COMMA) || (Character == KGVL.CLOSE_CURLY_BRACKET))
            {
                throw new SourceFileReadException(Parser, ExpectedValueError);
            }
            ValueExpression = _statementParser.ParseExpressionValue();
        }
        enumeration.AddConstant(new(ConstantName, ValueExpression, Origin));
    }

    private SourceFileReadException CreateInvalidHolderException(object holder,
        string holderTypeName,
        string targetTypeName)
    {
        if (holder is PackNameSpace NameSpace)
        {
            return new(Parser, ErrorCreator.CannotHoldMemberInNamespace
                .CreateOptions(NameSpace.SelfIdentifier.SourceCodeName, targetTypeName));
        }
        if (holder is PackMember Member)
        {
            return new(Parser, ErrorCreator.CannotHoldMemberInMember.CreateOptions(
                holderTypeName, Member.SelfIdentifier.SourceCodeName, targetTypeName));
        }
        return new(Parser, ErrorCreator.CannotHoldMemberInUnknown
            .CreateOptions(targetTypeName));
    }

    /* Everything written as an optional return type followed by a name: constructors, operator
     * overloads, indexers, functions, properties and fields. Which one it is only becomes clear
     * after the name, so the cases are tried in order of how early they can be recognised. */
    private void ParseReturnTypedMember(object memberHolder,
        string memberHolderTypeName,
        string memberHolderName,
        PackMemberModifiers modifiers)
    {
        const string NAME_RETURN_TYPE_MEMBER = "field, property or function";

        if (TryParseConversionOperator(memberHolder, memberHolderTypeName, modifiers)
            || TryParseConstructor(memberHolder, memberHolderTypeName, memberHolderName, modifiers))
        {
            return;
        }

        TypeTargetIdentifier? ReturnType = ParseReturnType(NAME_RETURN_TYPE_MEMBER);
        TypeTargetIdentifier? ExplicitInterface = TryReadExplicitInterface();

        if (TryParseOperatorOverload(memberHolder, memberHolderTypeName, ReturnType, ExplicitInterface, modifiers)
            || TryParseIndexer(memberHolder, memberHolderTypeName, ReturnType, ExplicitInterface, modifiers))
        {
            return;
        }

        Identifier MemberIdentifier = ParseMemberSelfIdentifier(NAME_RETURN_TYPE_MEMBER);
        ErrorCreateOptions ErrorNoMember = ErrorCreator.ExpectedFieldOrPropertyOrFunction
            .CreateOptions(MemberIdentifier.SourceCodeName);

        Parser.SkipUntilNonWhitespace(ErrorNoMember);
        char NextChar = Parser.GetCharAtDataIndex();

        if ((ReturnType == null) || (NextChar == KGVL.GENERIC_TYPE_START)
            || (NextChar == KGVL.OPEN_PARENTHESIS))
        {
            ParseFunction(memberHolder, memberHolderTypeName, modifiers, ReturnType, MemberIdentifier,
                ExplicitInterface);
        }
        else if (Parser.HasStringAtIndex(Parser.DataIndex, KGVL.QUICK_METHOD_BODY)
            || (NextChar == KGVL.OPEN_CURLY_BRACKET))
        {
            ParseProperty(memberHolder, memberHolderTypeName, modifiers, ReturnType, MemberIdentifier,
                ExplicitInterface);
        }
        else if ((NextChar == KGVL.ASSIGNMENT_OPERATOR) || (NextChar == KGVL.SEMICOLON))
        {
            /* The field is still read, so that only this is reported about it. */
            if (ExplicitInterface != null)
            {
                AddError(ErrorCreator.ExplicitInterfaceField.CreateOptions(MemberIdentifier.SourceCodeName));
            }
            ParseField(memberHolder, memberHolderTypeName, modifiers, ReturnType, MemberIdentifier);
        }
        else
        {
            throw new SourceFileReadException(Parser, ErrorNoMember);
        }
    }

    /* "implicit operator SomeType(...)" and its explicit counterpart, which name their result
     * where every other member names its return type. */
    private bool TryParseConversionOperator(object memberHolder,
        string memberHolderTypeName,
        PackMemberModifiers modifiers)
    {
        int StartIndex = Parser.DataIndex;
        string Keyword = ReadKeywordOrEmpty();

        if ((Keyword != KGVL.KEYWORD_IMPLICIT) && (Keyword != KGVL.KEYWORD_EXPLICIT))
        {
            Parser.DataIndex = StartIndex;
            return false;
        }

        OverloadableOperator ConversionKind = Keyword == KGVL.KEYWORD_IMPLICIT
            ? OverloadableOperator.ImplicitCast : OverloadableOperator.ExplicitCast;

        /* An explicit implementation names its interface between the two keywords, as in
         * "explicit IFoo<T>.operator int(...)". */
        TypeTargetIdentifier? ExplicitInterface = TryReadExplicitInterface();
        Parser.SkipUntilNonWhitespace(null);
        if (ReadKeywordOrEmpty() != KGVL.KEYWORD_OPERATOR)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedOperatorKeyword.CreateOptions());
        }

        Parser.SkipUntilNonWhitespace(null);
        TypeTargetIdentifier TargetType = Parser.ReadTypeTargetIdentifier(
            ErrorCreator.ExpectedConversionTargetType.CreateOptions());

        AddOperatorOverload(memberHolder, memberHolderTypeName, ConversionKind,
            BuildOperatorFunction(memberHolderTypeName, modifiers, TargetType, ExplicitInterface,
                new Identifier(KGVL.NAME_OPERATOR_OVERLOAD)));
        return true;
    }

    /* "IFoo<int>." before a member's name, which makes the member implement that interface's member
     * explicitly, the interface's name being every name before the last '.', as in "KGVL.IFoo.". The name
     * after it is the member's own, or a keyword such as "operator" or "this". It is read speculatively,
     * a name at a time: one with no '.' after it is the member's, and the cursor is put back to it. */
    private TypeTargetIdentifier? TryReadExplicitInterface()
    {
        int StartIndex = Parser.DataIndex;
        Parser.SkipUntilNonWhitespace(null);

        /* Each name after the first holds the ones before it, a link of a chain, as in any type's name. */
        using NestingLevel Chain = Parser.Nesting.Mark();
        TypeTargetIdentifier? Interface = null;
        while (Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()))
        {
            int SegmentIndex = Parser.DataIndex;
            TypeTargetIdentifier Segment = Parser.ReadTypeNameSegment(Interface, null);
            if (Parser.TrySkipQualifiedNameSeparator())
            {
                Parser.Nesting.Deepen();
                Interface = Segment;
                continue;
            }

            /* An interface written as an array or with '?' is still taken for one, for the resolver to
             * report. */
            Parser.ReadTypeLevels(Segment, null);
            if (Segment.IsArrayOrNullable && Parser.TrySkipQualifiedNameSeparator())
            {
                Interface = Segment;
                break;
            }
            Parser.DataIndex = SegmentIndex;
            break;
        }

        if (Interface == null)
        {
            Parser.DataIndex = StartIndex;
        }
        return Interface;
    }

    /* A constructor is a name with no return type which matches the type holding it. */
    private bool TryParseConstructor(object memberHolder,
        string memberHolderTypeName,
        string memberHolderName,
        PackMemberModifiers modifiers)
    {
        int StartIndex = Parser.DataIndex;
        Parser.SkipUntilNonWhitespace(null);

        string Name = ReadKeywordOrEmpty();
        Parser.SkipUntilNonWhitespace(null);

        if ((Name.Length == 0) || (Name != memberHolderName)
            || (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS))
        {
            Parser.DataIndex = StartIndex;
            return false;
        }

        if (memberHolder is not IPackFunctionHolder FunctionHolder)
        {
            throw CreateInvalidHolderException(memberHolder, memberHolderTypeName, KGVL.NAME_CONSTRUCTOR);
        }

        PackConstructor Constructor = new(new Identifier(Name), SourceFile)
        {
            Modifiers = modifiers,
            SourceFileOrigin = new(Parser.Line)
        };
        Parser.IncrementDataIndex();
        Constructor.Parameters.SetFrom(ParseFunctionParameters(Name, KGVL.NAME_CONSTRUCTOR,
            KGVL.CLOSE_PARENTHESIS));
        ConsumeParameterListEnd(KGVL.CLOSE_PARENTHESIS);

        ParseConstructorChain(Constructor);
        ParseFunctionBody(Constructor, modifiers);

        FunctionHolder.AddFunction(Constructor);
        return true;
    }

    /* The ": this(...)" or ": base(...)" which runs another constructor first. */
    private void ParseConstructorChain(PackConstructor constructor)
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.COLON)
        {
            return;
        }
        Parser.IncrementDataIndex();
        Parser.SkipUntilNonWhitespace(null);

        string Keyword = ReadKeywordOrEmpty();
        constructor.ChainKind = Keyword switch
        {
            KGVL.KEYWORD_THIS => ConstructorChainKind.This,
            KGVL.KEYWORD_BASE => ConstructorChainKind.Base,
            _ => ConstructorChainKind.None
        };

        if (constructor.ChainKind == ConstructorChainKind.None)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedConstructorChainTarget.CreateOptions());
        }

        Parser.SkipUntilNonWhitespace(null);
        ParseChainArguments(constructor.ChainArguments);
    }

    /* The bracketed arguments passed on to another constructor, from '(' through ')'. */
    private void ParseChainArguments(StatementCollection arguments)
    {
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedOpenParenthesis.CreateOptions());
        }
        Parser.IncrementDataIndex();
        Parser.SkipUntilNonWhitespace(null);

        while (Parser.IsMoreDataAvailable && (Parser.GetCharAtDataIndex() != KGVL.CLOSE_PARENTHESIS))
        {
            arguments.AddStatement(_statementParser.ParseExpressionValue());
            Parser.SkipUntilNonWhitespace(null);

            if (Parser.GetCharAtDataIndex() != KGVL.COMMA)
            {
                break;
            }
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(null);
        }

        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedCloseParenthesis.CreateOptions());
        }
        Parser.IncrementDataIndex();
    }

    /* "SomeType operator +(...)", where the return type, and the interface of an explicit
     * implementation if there is one, have already been read. */
    private bool TryParseOperatorOverload(object memberHolder,
        string memberHolderTypeName,
        TypeTargetIdentifier? returnType,
        TypeTargetIdentifier? explicitInterface,
        PackMemberModifiers modifiers)
    {
        int StartIndex = Parser.DataIndex;
        Parser.SkipUntilNonWhitespace(null);

        if (ReadKeywordOrEmpty() != KGVL.KEYWORD_OPERATOR)
        {
            Parser.DataIndex = StartIndex;
            return false;
        }

        Parser.SkipUntilNonWhitespace(null);
        OverloadableOperator? Overloaded = ReadOverloadableOperator();

        /* Only the operator is wrong, and the declaration around it is still readable, so it is read
         * and just not added. Throwing instead would have recovery skip the parameter list and then
         * misread the body after it as a member of its own. */
        if (Overloaded == null)
        {
            AddError(ErrorCreator.UnoverloadableOperator.CreateOptions());
            SkipUnoverloadableOperator();
        }

        PackFunction Function = BuildOperatorFunction(memberHolderTypeName, modifiers, returnType,
            explicitInterface, new Identifier(KGVL.NAME_OPERATOR_OVERLOAD));
        if (Overloaded != null)
        {
            AddOperatorOverload(memberHolder, memberHolderTypeName, GetOperatorByArity(Overloaded.Value, Function),
                Function);
        }
        return true;
    }

    /* Whatever stands where the operator should, such as "&&" or "true". It ends where the parameter
     * list starts, or at anything which could not be part of an operator. */
    private void SkipUnoverloadableOperator()
    {
        while (Parser.IsMoreDataAvailable
            && !char.IsWhiteSpace(Parser.GetCharAtDataIndex())
            && (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
            && (Parser.GetCharAtDataIndex() != KGVL.SEMICOLON)
            && (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
            && (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET))
        {
            Parser.IncrementDataIndex();
        }
    }

    /* "+" and "-" are spelled the same whether they take one operand or two, so a single parameter is
     * what makes them unary. Any other wrong count is left for the resolver to reject. */
    private OverloadableOperator GetOperatorByArity(OverloadableOperator spelledOperator, PackFunction function)
    {
        if (function.Parameters.Count != 1)
        {
            return spelledOperator;
        }

        return spelledOperator switch
        {
            OverloadableOperator.Addition => OverloadableOperator.UnaryPlus,
            OverloadableOperator.Subtraction => OverloadableOperator.Negation,
            _ => spelledOperator
        };
    }

    private PackFunction BuildOperatorFunction(string memberHolderTypeName,
        PackMemberModifiers modifiers,
        TypeTargetIdentifier? returnType,
        TypeTargetIdentifier? explicitInterface,
        Identifier identifier)
    {
        PackFunction Function = new(identifier, SourceFile)
        {
            Modifiers = modifiers,
            ReturnType = returnType,
            ExplicitInterface = explicitInterface,
            SourceFileOrigin = new(Parser.Line)
        };

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedOpenParenthesis.CreateOptions());
        }
        Parser.IncrementDataIndex();

        Function.Parameters.SetFrom(ParseFunctionParameters(identifier.SourceCodeName,
            KGVL.NAME_OPERATOR_OVERLOAD, KGVL.CLOSE_PARENTHESIS));
        ConsumeParameterListEnd(KGVL.CLOSE_PARENTHESIS);
        ParseFunctionBody(Function, modifiers);
        return Function;
    }

    private void AddOperatorOverload(object memberHolder,
        string memberHolderTypeName,
        OverloadableOperator overloadedOperator,
        PackFunction function)
    {
        if (memberHolder is not IOperatorOverloadHolder OverloadHolder)
        {
            throw CreateInvalidHolderException(memberHolder, memberHolderTypeName,
                KGVL.NAME_OPERATOR_OVERLOAD);
        }
        OverloadHolder.OperatorOverloads.AddOverload(new(overloadedOperator, function));
    }

    /* Only the operators OverloadableOperator lists can be overloaded, so an unknown spelling here
     * is reported rather than guessed at. The whole run of operator characters has to match one
     * spelling exactly, so that "&&" or "+=" is reported as not overloadable instead of being read as
     * "&" or "+" with something unexpected after it. Nothing is consumed when there is no match. */
    private OverloadableOperator? ReadOverloadableOperator()
    {
        int StartIndex = Parser.DataIndex;
        StringBuilder Spelling = new();

        while (Parser.IsMoreDataAvailable && _overloadableOperatorChars.Contains(Parser.GetCharAtDataIndex()))
        {
            Spelling.Append(Parser.GetCharAtDataIndex());
            Parser.IncrementDataIndex();
        }

        if (_overloadableOperators.TryGetValue(Spelling.ToString(), out OverloadableOperator Operator))
        {
            return Operator;
        }

        Parser.DataIndex = StartIndex;
        return null;
    }

    /* "SomeType this[...] { get; set; }", or "SomeType IFoo.this[...]" implementing an interface's. */
    private bool TryParseIndexer(object memberHolder,
        string memberHolderTypeName,
        TypeTargetIdentifier? returnType,
        TypeTargetIdentifier? explicitInterface,
        PackMemberModifiers modifiers)
    {
        int StartIndex = Parser.DataIndex;
        Parser.SkipUntilNonWhitespace(null);

        if (ReadKeywordOrEmpty() != KGVL.KEYWORD_THIS)
        {
            Parser.DataIndex = StartIndex;
            return false;
        }

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_SQUARE_BRACKET)
        {
            Parser.DataIndex = StartIndex;
            return false;
        }

        if (returnType == null)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.VoidIndexer.CreateOptions());
        }
        if (memberHolder is not IPackFunctionHolder FunctionHolder)
        {
            throw CreateInvalidHolderException(memberHolder, memberHolderTypeName, KGVL.NAME_INDEXER);
        }

        PackIndexer Indexer = new(new Identifier(KGVL.NAME_INDEXER), returnType, SourceFile)
        {
            Modifiers = modifiers,
            ExplicitInterface = explicitInterface,
            SourceFileOrigin = new(Parser.Line)
        };

        Parser.IncrementDataIndex();
        Indexer.Parameters.SetFrom(ParseFunctionParameters(KGVL.NAME_INDEXER, KGVL.NAME_INDEXER,
            KGVL.CLOSE_SQUARE_BRACKET));
        ConsumeParameterListEnd(KGVL.CLOSE_SQUARE_BRACKET);

        /* "SomeType this[...] => value;" is an indexer with nothing but a getter, as a property can be. */
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.HasStringAtIndex(Parser.DataIndex, KGVL.QUICK_METHOD_BODY))
        {
            Indexer.GetFunction = ParseExpressionBodiedGetter(modifiers);
        }
        else
        {
            ParseAccessorBlock(KGVL.NAME_INDEXER, Indexer);
        }

        FunctionHolder.AddIndexer(Indexer);
        return true;
    }

    private void ParseFunction(object memberHolder,
        string memberHolderTypeName,
        PackMemberModifiers modifiers,
        TypeTargetIdentifier? returnType,
        Identifier identifier,
        TypeTargetIdentifier? explicitInterface)
    {
        if (memberHolder is not IPackFunctionHolder FunctionHolder)
        {
            throw CreateInvalidHolderException(memberHolder, memberHolderTypeName, KGVL.NAME_FUNCTION);
        }

        PackFunction Function = new(identifier, SourceFile)
        {
            Modifiers = modifiers,
            ReturnType = returnType,
            ExplicitInterface = explicitInterface,
            SourceFileOrigin = new(Parser.Line)
        };

        ParseGenericParameters(identifier.SourceCodeName, KGVL.NAME_FUNCTION, Function.GenericParameters);

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedOpenParenthesis.CreateOptions());
        }
        Parser.IncrementDataIndex();

        Function.Parameters.SetFrom(ParseFunctionParameters(identifier.SourceCodeName,
            KGVL.NAME_FUNCTION, KGVL.CLOSE_PARENTHESIS));
        ConsumeParameterListEnd(KGVL.CLOSE_PARENTHESIS);

        ParseGenericConstraints(identifier.SourceCodeName, KGVL.NAME_FUNCTION, Function.GenericParameters);
        ParseFunctionBody(Function, modifiers);

        FunctionHolder.AddFunction(Function);
    }

    /* A body is either a braced run of statements, a "=>" and a single value, or a ';' for members
     * which deliberately have none, such as abstract and built in ones. */
    private void ParseFunctionBody(PackFunction function, PackMemberModifiers modifiers)
    {
        Parser.SkipUntilNonWhitespace(null);

        if (Parser.GetCharAtDataIndex() == KGVL.SEMICOLON)
        {
            Parser.IncrementDataIndex();
            return;
        }

        if (Parser.HasStringAtIndex(Parser.DataIndex, KGVL.QUICK_METHOD_BODY))
        {
            Parser.IncrementDataIndexNTimes(KGVL.QUICK_METHOD_BODY.Length);
            Parser.SkipUntilNonWhitespace(null);

            /* The single value of a "=>" body is what the function returns, so it is stored the
             * same way an explicit return would be. A throw expression returns nothing, and is stored
             * as the throw statement it amounts to. A function returning nothing only runs the value,
             * which is why the function remembers how its body was written. */
            Statement Body = _statementParser.ParseExpressionBody();
            function.Statements = new();
            function.Statements.AddStatement((Body is ThrowStatement) ? Body
                : new ReturnStatement() { ReturnValue = Body, Origin = Body.Origin });
            function.IsExpressionBodied = true;

            Parser.SkipUntilNonWhitespace(null);
            if (Parser.GetCharAtDataIndex() != KGVL.SEMICOLON)
            {
                throw new SourceFileReadException(Parser,
                    ErrorCreator.ExpectedStatementEnd.CreateOptions(KGVL.SEMICOLON));
            }
            Parser.IncrementDataIndex();
            return;
        }

        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedFunctionBody.CreateOptions());
        }

        function.Statements = _statementParser.ParseStatementBody();
    }

    private void ParseField(object memberHolder,
        string memberHolderTypeName,
        PackMemberModifiers modifiers,
        TypeTargetIdentifier returnType,
        Identifier identifier)
    {
        if (memberHolder is not IPackFieldHolder FieldHolder)
        {
            throw CreateInvalidHolderException(memberHolder, memberHolderTypeName, KGVL.NAME_FIELD);
        }

        PackField Field = new(identifier, returnType, SourceFile)
        {
            Modifiers = modifiers,
            SourceFileOrigin = new(Parser.Line)
        };

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() == KGVL.ASSIGNMENT_OPERATOR)
        {
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(null);
            Field.InitialValue = _statementParser.ParseExpressionValue();
            Parser.SkipUntilNonWhitespace(null);
        }
        else if (Field.HasModifier(PackMemberModifiers.Const))
        {
            AddError(ErrorCreator.ConstantWithoutValue.CreateOptions(identifier.SourceCodeName));
        }

        if (Parser.GetCharAtDataIndex() != KGVL.SEMICOLON)
        {
            throw new SourceFileReadException(Parser,
                ErrorCreator.ExpectedStatementEnd.CreateOptions(KGVL.SEMICOLON));
        }
        Parser.IncrementDataIndex();

        FieldHolder.AddField(Field);
    }

    private void ParseProperty(object memberHolder,
        string memberHolderTypeName,
        PackMemberModifiers modifiers,
        TypeTargetIdentifier returnType,
        Identifier identifier,
        TypeTargetIdentifier? explicitInterface)
    {
        if (memberHolder is not IPackFunctionHolder FunctionHolder)
        {
            throw CreateInvalidHolderException(memberHolder, memberHolderTypeName, KGVL.NAME_PROPERTY);
        }

        PackProperty Property = new(identifier, returnType, SourceFile)
        {
            Modifiers = modifiers,
            ExplicitInterface = explicitInterface,
            SourceFileOrigin = new(Parser.Line)
        };

        Parser.SkipUntilNonWhitespace(null);

        /* "SomeType Name => value;" is a property with nothing but a getter. */
        if (Parser.HasStringAtIndex(Parser.DataIndex, KGVL.QUICK_METHOD_BODY))
        {
            Property.GetFunction = ParseExpressionBodiedGetter(modifiers);
            FunctionHolder.AddProperty(Property);
            return;
        }

        ParseAccessorBlock(KGVL.NAME_PROPERTY, Property);

        /* A property may be given a starting value, as in "public int Count { get; set; } = 3;". */
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() == KGVL.ASSIGNMENT_OPERATOR)
        {
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(null);
            Property.InitialValue = _statementParser.ParseExpressionValue();

            Parser.SkipUntilNonWhitespace(null);
            if (Parser.GetCharAtDataIndex() != KGVL.SEMICOLON)
            {
                throw new SourceFileReadException(Parser,
                    ErrorCreator.ExpectedStatementEnd.CreateOptions(KGVL.SEMICOLON));
            }
            Parser.IncrementDataIndex();
        }

        FunctionHolder.AddProperty(Property);
    }

    /* The "=> value" of a property or indexer written with no accessor block, which is its getter's
     * body. */
    private PackFunction ParseExpressionBodiedGetter(PackMemberModifiers modifiers)
    {
        PackFunction Getter = new(new Identifier(KGVL.KEYWORD_GET), SourceFile)
        {
            SourceFileOrigin = new(Parser.Line)
        };
        ParseFunctionBody(Getter, modifiers);
        return Getter;
    }

    /* The braced "{ get; set; }" of a property or indexer. Each accessor is stored as a function
     * so that a body written for it has somewhere to live. An accessor repeating one already read is
     * reported and dropped, and "set" and "init" count as the same one, since both set the member. */
    private void ParseAccessorBlock(string memberTypeName, IPackAccessorHolder holder)
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser,
                ErrorCreator.ExpectedAccessorBlockStart.CreateOptions(memberTypeName));
        }
        Parser.IncrementDataIndex();
        Parser.SkipUntilNonWhitespace(null);

        bool HasGetter = false;
        bool HasSetter = false;
        while (Parser.IsMoreDataAvailable && (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET))
        {
            PackMemberModifiers AccessorModifiers = ParseAccessorModifiers();

            Parser.SkipUntilNonWhitespace(null);
            CompilerMessageLocation AccessorLocation = GetCurrentLocation();
            string Keyword = ReadKeywordOrEmpty();

            PackFunction Accessor = new(new Identifier(Keyword), SourceFile)
            {
                Modifiers = AccessorModifiers,
                SourceFileOrigin = new(Parser.Line)
            };
            ParseFunctionBody(Accessor, AccessorModifiers);

            bool IsGetter = Keyword == KGVL.KEYWORD_GET;
            bool IsSetter = (Keyword == KGVL.KEYWORD_SET) || (Keyword == KGVL.KEYWORD_INIT);
            if (!IsGetter && !IsSetter)
            {
                throw new SourceFileReadException(Parser,
                    ErrorCreator.ExpectedAccessor.CreateOptions(memberTypeName));
            }

            if ((IsGetter && HasGetter) || (IsSetter && HasSetter))
            {
                AddError(ErrorCreator.DuplicateAccessor.CreateOptions(Keyword, memberTypeName), AccessorLocation);
            }
            else if (IsGetter)
            {
                holder.GetFunction = Accessor;
                HasGetter = true;
            }
            else if (Keyword == KGVL.KEYWORD_SET)
            {
                holder.SetFunction = Accessor;
                HasSetter = true;
            }
            else
            {
                holder.InitFunction = Accessor;
                HasSetter = true;
            }

            Parser.SkipUntilNonWhitespace(null);
        }

        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser,
                ErrorCreator.ExpectedAccessorBlockEnd.CreateOptions(memberTypeName));
        }
        Parser.IncrementDataIndex();
    }

    /* An accessor may narrow its member's access, as in "{ get; private set; }". */
    private PackMemberModifiers ParseAccessorModifiers()
    {
        PackMemberModifiers Modifiers = PackMemberModifiers.None;

        while (true)
        {
            Parser.SkipUntilNonWhitespace(null);
            int StartIndex = Parser.DataIndex;

            string Keyword = ReadKeywordOrEmpty();
            PackMemberModifiers Modifier = StringToModifier(Keyword);

            if ((Keyword.Length == 0) || (Modifier == PackMemberModifiers.None))
            {
                Parser.DataIndex = StartIndex;
                return Modifiers;
            }
            Modifiers = CombineModifier(Modifiers, Modifier);
        }
    }

    /* ParseFunctionParameters stops on the character ending the list rather than consuming it, so
     * that its callers can report a missing one themselves. */
    private void ConsumeParameterListEnd(char endChar)
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != endChar)
        {
            throw new SourceFileReadException(Parser,
                ErrorCreator.ExpectedParameterListEnd.CreateOptions(endChar));
        }
        Parser.IncrementDataIndex();
    }

    /* Reads the next word when there is one, without the error a bare ReadIdentifier would raise,
     * so that callers speculating on what comes next can put the cursor back instead. */
    private string ReadKeywordOrEmpty()
    {
        Parser.SkipUntilNonWhitespace(null);
        return Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            ? Parser.ReadIdentifier(null) : string.Empty;
    }

    /* The base list after a type's name. As in C#, a record with a parameter list passes its base record's
     * constructor arguments after the first entry, as in "record B(int X) : A(X)", which its primary
     * constructor keeps as a "base" chain, the way a written constructor keeps ": base(...)". */
    internal void ParseMemberExtensions(IPackMemberExtender extender,
        string extenderTypeName,
        string extenderName,
        PackConstructor? primaryConstructor)
    {
        ErrorCreateOptions IdentifierError = ErrorCreator.ExpectedExtendedMemberIdentifier
            .CreateOptions(extenderTypeName, extenderName);
        ErrorCreateOptions ExtendEndError = ErrorCreator.UnexpectedExtendedMemberEnd
            .CreateOptions(extenderTypeName, extenderName);

        Parser.SkipUntilNonWhitespace(null);

        bool IsAnExtensionExpected = Parser.GetCharAtDataIndex() == KGVL.COLON;
        while (IsAnExtensionExpected)
        {
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(IdentifierError);

            if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()) && (extender.ExtendedMemberCount > 0))
            {
                throw new SourceFileReadException(Parser, ExtendEndError);
            }

            TypeTargetIdentifier Extended = Parser.ReadTypeTargetIdentifier(IdentifierError);
            extender.AddExtendedMember(Extended);

            Parser.SkipUntilNonWhitespace(null);
            if (Parser.GetCharAtDataIndex() == KGVL.OPEN_PARENTHESIS)
            {
                ParseBaseArguments(Extended, extenderTypeName, extenderName, extender is PackClass,
                    primaryConstructor, extender.ExtendedMemberCount == 1);
                Parser.SkipUntilNonWhitespace(null);
            }
            IsAnExtensionExpected = Parser.GetCharAtDataIndex() == KGVL.COMMA;
        }
    }

    /* Arguments which cannot be passed where they are written are still read, so that only this is
     * reported about them. */
    private void ParseBaseArguments(TypeTargetIdentifier baseType,
        string extenderTypeName,
        string extenderName,
        bool isClass,
        PackConstructor? primaryConstructor,
        bool isFirstBase)
    {
        CompilerMessageLocation Location = GetCurrentLocation();
        /* A record structure has a primary constructor too, but no base class to pass anything to. */
        if ((primaryConstructor != null) && isFirstBase && isClass)
        {
            primaryConstructor.ChainKind = ConstructorChainKind.Base;
            ParseChainArguments(primaryConstructor.ChainArguments);
            return;
        }

        ParseChainArguments(new StatementCollection());
        if (!isClass)
        {
            AddError(ErrorCreator.BaseArgumentsWithoutBaseClass.CreateOptions(extenderTypeName, extenderName,
                baseType.ToString()), Location);
        }
        else if (primaryConstructor == null)
        {
            AddError(ErrorCreator.BaseArgumentsWithoutParameterList.CreateOptions(extenderTypeName, extenderName,
                baseType.ToString()), Location);
        }
        else
        {
            AddError(ErrorCreator.BaseArgumentsNotFirst.CreateOptions(extenderName, baseType.ToString()),
                Location);
        }
    }

    private FunctionParameterModifier StringToParamModifier(string value)
    {
        return value switch
        {
            KGVL.KEYWORD_IN => FunctionParameterModifier.In,
            KGVL.KEYWORD_OUT => FunctionParameterModifier.Out,
            KGVL.KEYWORD_REF => FunctionParameterModifier.Ref,
            KGVL.KEYWORD_PARAMS => FunctionParameterModifier.Params,
            _ => FunctionParameterModifier.None
        };
    }

    private FunctionParameterCollection ParseFunctionParameters(string memberName,
        string memberTypeName,
        char paramsListEndChar)
    {
        ErrorCreateOptions ExpectedParamOrEndError = ErrorCreator.ExpectedParametersRegularOrEnd
                .CreateOptions(memberTypeName, memberName);
        ErrorCreateOptions ExpectedTypeError = ErrorCreator.ExpectedParameterType
                .CreateOptions(memberTypeName, memberName);
        ErrorCreateOptions ExpectedIdentifierError = ErrorCreator.ExpectedParameterIdentifier
                .CreateOptions(memberTypeName, memberName);
        ErrorCreateOptions ExpectedParamTypeOrModifier = ErrorCreator.ExpectedParameterTypeOrModifier
                .CreateOptions(memberTypeName, memberName);

        FunctionParameterCollection Params = new();

        Parser.SkipUntilNonWhitespace(ExpectedParamOrEndError);
        bool IsParameterExpected = Parser.GetCharAtDataIndex() != paramsListEndChar;
        while (IsParameterExpected)
        {
            if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()))
            {
                throw new SourceFileReadException(Parser, ErrorCreator.UnexpectedParameterEndError
                    .CreateOptions(memberTypeName, memberName));
            }

            int StartIndex = Parser.DataIndex;
            string FirstWord = Parser.ReadIdentifier(null);
            FunctionParameterModifier Modifier = StringToParamModifier(FirstWord);

            if (Modifier != FunctionParameterModifier.None)
            {
                Parser.SkipUntilNonWhitespace(ExpectedTypeError);
            }
            else
            {
                Parser.DataIndex = StartIndex;
            }

            TypeTargetIdentifier ParamType = Parser.ReadTypeTargetIdentifier(ExpectedTypeError);
            Parser.SkipUntilNonWhitespace(ExpectedIdentifierError);
            string ParamName = Parser.ReadIdentifier(ExpectedIdentifierError);
            Parser.SkipUntilNonWhitespace(ExpectedParamOrEndError);

            /* "= value" gives the parameter a default, which makes it optional. */
            Statement? DefaultValue = null;
            if ((Parser.GetCharAtDataIndex() == KGVL.ASSIGNMENT_OPERATOR)
                && !Parser.HasStringAtIndex(Parser.DataIndex, KGVL.OPERATOR_EQUALS))
            {
                Parser.IncrementDataIndex();
                DefaultValue = _statementParser.ParseExpressionValue();
                Parser.SkipUntilNonWhitespace(ExpectedParamOrEndError);
            }
            Params.AddItem(new(ParamType, new(ParamName), Modifier) { DefaultValue = DefaultValue });

            char NextChar = Parser.GetCharAtDataIndex();
            IsParameterExpected = NextChar == KGVL.COMMA;
            if (IsParameterExpected)
            {
                Parser.IncrementDataIndex();
                Parser.SkipUntilNonWhitespace(ExpectedParamTypeOrModifier);
            }
        }

        return Params;
    }

    private void ParseGenericConstraints(
        string memberName,
        string memberTypeName,
        GenericTypeParameterCollection parameters)
    {
        Parser.SkipUntilNonWhitespace(null);

        int SavedIndex = Parser.DataIndex;
        while (Parser.ReadIdentifier(null) == KGVL.KEYWORD_WHERE)
        {
            Parser.SkipUntilNonWhitespace(ErrorCreator.ExpectedGenericTypeNameForConstraint
                .CreateOptions(memberTypeName, memberName));
            ParseSingleGenericParameterConstraints(memberName, memberTypeName, parameters);

            SavedIndex = Parser.DataIndex;
            Parser.SkipUntilNonWhitespace(null);
        }

        Parser.DataIndex = SavedIndex;
    }

    /* A second clause for the same parameter is read, so that parsing carries on after it, but only the
     * first clause is kept. */
    private void ParseSingleGenericParameterConstraints(
        string memberName,
        string memberTypeName,
        GenericTypeParameterCollection parameters)
    {
        CompilerMessageLocation ClauseLocation = GetCurrentLocation();
        string TypeParamName = Parser.ReadIdentifier(ErrorCreator.ExpectedGenericTypeNameForConstraint
            .CreateOptions(memberTypeName, memberName));

        GenericTypeParameter Parameter = parameters.GetBySourceCodeName(TypeParamName) ??
            throw new SourceFileReadException(Parser, ErrorCreator.GenericParameterNotFound
            .CreateOptions(TypeParamName, memberTypeName, memberName));

        ErrorCreateOptions ExpectStartError = ErrorCreator.GenericParameterConstraintStartNotFound
            .CreateOptions(TypeParamName, memberTypeName, memberName);

        Parser.SkipUntilNonWhitespace(ExpectStartError);
        if (Parser.GetCharAtDataIndex() != KGVL.COLON)
        {
            throw new SourceFileReadException(Parser, ExpectStartError);
        }
        Parser.IncrementDataIndex();

        ErrorCreateOptions ExpectedConstraintError = ErrorCreator.ExpectedGenericConstraintIdentifier
            .CreateOptions(Parameter.SelfIdentifier.SourceCodeName, memberTypeName, memberName);
        List<GenericConstraint> Constraints = new();
        bool IsConstraintExpected = true;
        while (IsConstraintExpected)
        {
            Parser.SkipUntilNonWhitespace(ExpectedConstraintError);

            if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()) && (Constraints.Count > 0))
            {
                throw new SourceFileReadException(Parser, ErrorCreator.UnexpectedGenericConstraintEnd
                    .CreateOptions(memberTypeName, memberName));
            }

            TypeTargetIdentifier ConstraintType = Parser.ReadTypeTargetIdentifier(ExpectedConstraintError);
            SpecialGenericConstraint? SpecialConstraint = (ConstraintType.Qualifier == null)
                ? TryGetSpecialConstraint(ConstraintType.MainTarget.SourceCodeName) : null;
            GenericConstraint Constraint = SpecialConstraint != null ? new(SpecialConstraint.Value) : new(ConstraintType);
            Constraints.Add(Constraint);

            Parser.SkipUntilNonWhitespace(null);
            IsConstraintExpected = Parser.GetCharAtDataIndex() == KGVL.COMMA;
            if (IsConstraintExpected)
            {
                Parser.IncrementDataIndex();
            }
        }

        if (Parameter.Constraints.Length > 0)
        {
            AddError(ErrorCreator.DuplicateConstraintClause.CreateOptions(TypeParamName, memberTypeName,
                memberName), ClauseLocation);
            return;
        }
        Parameter.Constraints = Constraints.ToArray();
    }

    private SpecialGenericConstraint? TryGetSpecialConstraint(string constraintName)
    {
        return constraintName switch
        {
            KGVL.KEYWORD_CLASS => SpecialGenericConstraint.Class,
            KGVL.KEYWORD_STRUCT => SpecialGenericConstraint.Struct,
            KGVL.KEYWORD_NOTNULL => SpecialGenericConstraint.NotNull,
            _ => null
        };
    }

    private bool ParseGenericParameters(string memberName,
        string memberTypeName,
        GenericTypeParameterCollection parameters)
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.GENERIC_TYPE_START)
        {
            return false;
        }
        Parser.IncrementDataIndex();

        bool IsParameterExpected = true;
        while (IsParameterExpected)
        {
            ErrorCreateOptions ExpectedIdentifierError = ErrorCreator.ExpectedGenericParameterIdentifier
                .CreateOptions(memberTypeName, memberName);

            Parser.SkipUntilNonWhitespace(ExpectedIdentifierError);
            if (Parser.GetCharAtDataIndex() == KGVL.GENERIC_TYPE_END) // Test edge case for better error messages.
            {
                throw new SourceFileReadException(Parser, ErrorCreator.GenericParametersUnexpectedEnd
                    .CreateOptions(memberTypeName, memberName));
            }

            string Identifier = Parser.ReadIdentifier(ExpectedIdentifierError);
            parameters.AddItem(new(new(Identifier), null));

            Parser.SkipUntilNonWhitespace(ErrorCreator.ExpectedGenericParameterCommaOrEnd
                    .CreateOptions(memberTypeName, memberName));

            IsParameterExpected = Parser.GetCharAtDataIndex() == KGVL.COMMA;
            if (IsParameterExpected)
            {
                Parser.IncrementDataIndex();
            }
        }

        ErrorCreateOptions ErrorExpectedParameterEnd = ErrorCreator.ExpectedGenericParameterEnd
                .CreateOptions(memberTypeName, memberName);
        Parser.SkipUntilNonWhitespace(ErrorExpectedParameterEnd);
        if (Parser.GetCharAtDataIndex() != KGVL.GENERIC_TYPE_END)
        {
            throw new SourceFileReadException(Parser, ErrorExpectedParameterEnd);
        }
        Parser.IncrementDataIndex();
        return true;
    }
}