using KeigValCompiler.Error;
using KeigValCompiler.Semantician;
using KeigValCompiler.Semantician.Member;
using KeigValCompiler.Semantician.Member.Code;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KeigValCompiler.Source.Parser;

internal class StatementParser : AbstractParserBase
{
    // Private fields.
    private readonly ExpressionParser _expressionParser;

    private static readonly char[] _statementResumeChars = new char[] { KGVL.SEMICOLON };
    private static readonly char[] _statementTerminatorChars = new char[] { KGVL.CLOSE_CURLY_BRACKET };


    // Constructors.
    public StatementParser(PackParsingContext context) : base(context)
    {
        _expressionParser = new(context, this);
    }


    // Methods.
    internal Statement ParseStatement()
    {
        return ParseStatementInternal(KGVL.SEMICOLON);
    }

    /* One value, with no terminator consumed. For the places outside a statement body which still
     * need a value, such as a field's starting value or a "=>" member body. */
    internal Statement ParseExpressionValue()
    {
        Parser.SkipUntilNonWhitespace(null);
        return _expressionParser.ParseExpression();
    }

    /* The value of a member's "=>" body, which may also be a throw expression. */
    internal Statement ParseExpressionBody()
    {
        Parser.SkipUntilNonWhitespace(null);
        return _expressionParser.ParseExpressionOrThrow();
    }

    /* A braced run of statements. One broken statement inside it is recovered from so that the
     * rest of the body still gets parsed and its errors still get reported. */
    internal StatementCollection ParseStatementBody()
    {
        StatementCollection Statements = new();

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedStatementBodyStart.CreateOptions());
        }
        Parser.IncrementDataIndex();

        while (Parser.IsMoreDataAvailable
            && Parser.SkipUntilNonWhitespace(null)
            && (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET))
        {
            try
            {
                Statements.AddStatement(ParseStatement());
            }
            catch (SourceFileReadException e)
            {
                if (!RecoverFromError(e, _statementResumeChars, _statementTerminatorChars)
                    || _statementTerminatorChars.Contains(Parser.GetCharAtDataIndex()))
                {
                    break;
                }
            }
        }

        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedStatementBodyEnd.CreateOptions());
        }
        Parser.IncrementDataIndex();
        return Statements;
    }

    /* The body of an "if" or a loop, which is either a braced run of statements or a single one. Whether it is
     * braced is given, as C# checks a single one further. */
    internal StatementCollection ParseVariableLengthStatement(out bool isBraced)
    {
        Parser.SkipUntilNonWhitespace(null);
        isBraced = Parser.GetCharAtDataIndex() == KGVL.OPEN_CURLY_BRACKET;
        if (isBraced)
        {
            return ParseStatementBody();
        }

        StatementCollection Statements = new();
        Statements.AddStatement(ParseStatement());
        return Statements;
    }


    // Private methods.
    /* Every statement is read through here, so each one inside another is a level deeper. */
    private Statement ParseStatementInternal(char stopChar)
    {
        using NestingLevel Level = Parser.Nesting.Enter();
        Parser.SkipUntilNonWhitespace(null);

        /* Captured before anything is consumed so that the origin points at the statement's start. */
        SourceFileOrigin Origin = new(Parser.Line);

        /* A lone ';' does nothing. Whether a block comes right after it is kept, as C# warns of one after a loop
         * whose body is a lone ';'. */
        if (Parser.GetCharAtDataIndex() == stopChar)
        {
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(null);
            return new EmptyStatement()
            {
                Origin = Origin,
                IsFollowedByBlock = Parser.GetCharAtDataIndex() == KGVL.OPEN_CURLY_BRACKET
            };
        }

        /* A block needs no terminator, as there is none after the closing bracket of an "if" either. */
        if (Parser.GetCharAtDataIndex() == KGVL.OPEN_CURLY_BRACKET)
        {
            BlockStatement Block = new() { Origin = Origin };
            Block.Body.SetFrom(ParseStatementBody());
            return Block;
        }

        int WordStartIndex = Parser.DataIndex;
        string Keyword = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            ? Parser.ReadIdentifier(null) : string.Empty;

        bool NeedsTerminator = true;
        Statement? ReturnedStatement = Keyword.Length > 0
            ? ParseKeywordStatement(Keyword, ref NeedsTerminator) : null;

        if (ReturnedStatement == null)
        {
            Parser.DataIndex = WordStartIndex;
            ReturnedStatement = ParseNonKeywordStatement();
        }
        ReturnedStatement.Origin = Origin;

        if (!NeedsTerminator)
        {
            return ReturnedStatement;
        }

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != stopChar)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedStatementEnd.CreateOptions(stopChar));
        }
        Parser.IncrementDataIndex();
        return ReturnedStatement;
    }

    /* Statements which end in a body rather than a terminator clear needsTerminator, because there
     * is no ';' after the closing bracket of an "if" or a "while". */
    private Statement? ParseKeywordStatement(string keyword, ref bool needsTerminator)
    {
        switch (keyword)
        {
            case KGVL.KEYWORD_CONTINUE:
                return new ContinueStatement();

            case KGVL.KEYWORD_BREAK:
                return new BreakStatement();

            case KGVL.KEYWORD_RETURN:
                return ParseReturnStatement();

            case KGVL.KEYWORD_THROW:
                return ParseThrowStatement();

            case KGVL.KEYWORD_YIELD:
                return ParseYieldStatement();

            case KGVL.KEYWORD_CONST:
                return ParseConstantDeclaration();

            case KGVL.KEYWORD_DO:
                return ParseDoWhileStatement();

            case KGVL.KEYWORD_TRY:
                needsTerminator = false;
                return ParseTryStatement();

            case KGVL.KEYWORD_IF:
                needsTerminator = false;
                return ParseIfStatement();

            case KGVL.KEYWORD_WHILE:
                needsTerminator = false;
                return ParseWhileStatement();

            case KGVL.KEYWORD_FOR:
                needsTerminator = false;
                return ParseForStatement();

            case KGVL.KEYWORD_FOREACH:
                needsTerminator = false;
                return ParseForEachStatement();

            case KGVL.KEYWORD_SWITCH:
                needsTerminator = false;
                return ParseSwitchStatement();

            case KGVL.KEYWORD_CHECKED:
            case KGVL.KEYWORD_UNCHECKED:
                return ParseCheckedBlock(keyword == KGVL.KEYWORD_CHECKED, ref needsTerminator);

            default:
                return null;
        }
    }

    /* "checked { ... }" or "unchecked { ... }". Followed by anything but a block, the keyword starts a value, as in
     * "checked(a + b)", which is read as any other value is, so null is given then. */
    private CheckedBlockStatement? ParseCheckedBlock(bool isChecked, ref bool needsTerminator)
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
        {
            return null;
        }

        needsTerminator = false;
        CheckedBlockStatement Block = new(isChecked);
        Block.Body.SetFrom(ParseStatementBody());
        return Block;
    }

    /* Value carrying statements. The terminating ';' is left for ParseStatementInternal. */
    private ReturnStatement ParseReturnStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() == KGVL.SEMICOLON)
        {
            return new ReturnStatement();
        }
        return new ReturnStatement() { ReturnValue = _expressionParser.ParseExpression() };
    }

    /* "const int a = 1;". Only a declaration can follow the keyword, and unlike a variable every name
     * in it has to be given its value there. */
    private VariableDeclarationStatement ParseConstantDeclaration()
    {
        Parser.SkipUntilNonWhitespace(null);
        if (!TryParseVariableDeclaration(out VariableDeclarationStatement? Declaration))
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedConstantDeclaration.CreateOptions());
        }

        Declaration!.IsConstant = true;
        foreach (VariableAssignment Constant in Declaration.Declarations)
        {
            if (Constant.Value == null)
            {
                AddError(ErrorCreator.ConstantWithoutValue.CreateOptions(Constant.SelfIdentifier.SourceCodeName));
            }
        }

        return Declaration;
    }

    private ThrowStatement ParseThrowStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        return new ThrowStatement(_expressionParser.ParseExpression());
    }

    private YieldStatement ParseYieldStatement()
    {
        Parser.SkipUntilNonWhitespace(null);

        int StartIndex = Parser.DataIndex;
        string Keyword = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            ? Parser.ReadIdentifier(null) : string.Empty;

        if (Keyword == KGVL.KEYWORD_BREAK)
        {
            return new YieldStatement();
        }

        if (Keyword != KGVL.KEYWORD_RETURN)
        {
            Parser.DataIndex = StartIndex;
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedYieldContinuation.CreateOptions());
        }

        Parser.SkipUntilNonWhitespace(null);
        return new YieldStatement(_expressionParser.ParseExpression());
    }


    /* Exception handling. As in C#, a "try" has "catch" clauses, a "finally" clause, or both. */
    private TryStatement ParseTryStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        StatementCollection TryBody = ParseStatementBody();
        int TryBodyEnd = Parser.DataIndex;

        Parser.SkipUntilNonWhitespace(null);
        List<CatchClause> CatchClauses = ParseCatchClauses();

        Parser.SkipUntilNonWhitespace(null);
        int SavedIndex = Parser.DataIndex;
        string Keyword = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            ? Parser.ReadIdentifier(null) : string.Empty;

        StatementCollection? FinallyBody = null;
        if (Keyword == KGVL.KEYWORD_FINALLY)
        {
            Parser.SkipUntilNonWhitespace(null);
            FinallyBody = ParseStatementBody();
        }
        else
        {
            Parser.DataIndex = SavedIndex;
        }
        if ((CatchClauses.Count == 0) && (FinallyBody == null))
        {
            /* Reported where the "try" block ends, where a clause was expected. */
            Parser.DataIndex = TryBodyEnd;
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedCatchClause.CreateOptions());
        }

        TryStatement TargetStatement = new()
        {
            FinallyBody = FinallyBody
        };
        TargetStatement.TryBody.SetFrom(TryBody);
        TargetStatement.CatchClauses.AddRange(CatchClauses);
        return TargetStatement;
    }

    /* The "catch" clauses of a "try", none or more. As in C#, nothing may follow the one with neither an exception
     * type nor a "when" condition, which catches every exception. */
    private List<CatchClause> ParseCatchClauses()
    {
        List<CatchClause> Clauses = new();

        int SavedIndex = Parser.DataIndex;
        string Keyword = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            ? Parser.ReadIdentifier(null) : string.Empty;

        while (Keyword == KGVL.KEYWORD_CATCH)
        {
            if (Clauses.Any(clause => clause.IsCatchAll))
            {
                /* Reported at the keyword, as C# reports it. */
                Parser.DataIndex = SavedIndex;
                throw new SourceFileReadException(Parser, ErrorCreator.CatchClauseAfterGeneralCatch.CreateOptions());
            }
            Clauses.Add(ParseSingleCatchClause());

            Parser.SkipUntilNonWhitespace(null);
            SavedIndex = Parser.DataIndex;
            Keyword = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
                ? Parser.ReadIdentifier(null) : string.Empty;
        }
        Parser.DataIndex = SavedIndex;
        return Clauses;
    }

    /* One "catch" clause, after its keyword: the exception type and name in brackets, which may be left out to catch
     * every exception, then an optional "when" condition, and the body. */
    private CatchClause ParseSingleCatchClause()
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            CatchClause General = new(null);
            General.WhenCondition = TryParseCatchWhenCondition();
            Parser.SkipUntilNonWhitespace(null);
            General.Body.SetFrom(ParseStatementBody());
            return General;
        }
        Parser.IncrementDataIndex();
        Parser.SkipUntilNonWhitespace(null);

        TypeTargetIdentifier ExceptionType = Parser.ReadTypeTargetIdentifier(
            ErrorCreator.ExpectedCaughtExceptionType.CreateOptions());
        Parser.SkipUntilNonWhitespace(null);

        /* The exception identifier is optional, as in "catch (SomeException)". */
        string ExceptionIdentifierName = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            ? Parser.ReadIdentifier(null) : string.Empty;
        Identifier? ExceptionIdentifier = ExceptionIdentifierName.Length > 0
            ? new(ExceptionIdentifierName) : null;

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedCatchClauseEnd.CreateOptions());
        }
        Parser.IncrementDataIndex();

        CatchClause Clause = new(ExceptionType);
        Clause.ExceptionIdentifier = ExceptionIdentifier;
        Clause.WhenCondition = TryParseCatchWhenCondition();

        Parser.SkipUntilNonWhitespace(null);
        Clause.Body.SetFrom(ParseStatementBody());
        return Clause;
    }

    /* "catch (E e) when (condition)" only runs the clause when the condition holds. */
    private Statement? TryParseCatchWhenCondition()
    {
        Parser.SkipUntilNonWhitespace(null);
        int StartIndex = Parser.DataIndex;

        if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            || (Parser.ReadIdentifier(null) != KGVL.KEYWORD_WHEN))
        {
            Parser.DataIndex = StartIndex;
            return null;
        }

        Parser.SkipUntilNonWhitespace(null);
        return ParseSimpleCondition();
    }


    /* Branching and loops. */
    private IfStatement ParseIfStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        Statement Condition = ParseSimpleCondition();

        Parser.SkipUntilNonWhitespace(null);
        StatementCollection IfBody = ParseVariableLengthStatement(out bool IsIfBodyBraced);
        StatementCollection? ElseBody = null;
        bool IsElseBodyBraced = false;

        Parser.SkipUntilNonWhitespace(null);
        int StartIndex = Parser.DataIndex;
        string Keyword = Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            ? Parser.ReadIdentifier(null) : string.Empty;

        if (Keyword == KGVL.KEYWORD_ELSE)
        {
            Parser.SkipUntilNonWhitespace(null);
            ElseBody = ParseVariableLengthStatement(out IsElseBodyBraced);
        }
        else
        {
            Parser.DataIndex = StartIndex;
        }

        IfStatement TargetStatement = new(Condition)
        {
            IsIfBodyBraced = IsIfBodyBraced,
            IsElseBodyBraced = IsElseBodyBraced
        };
        TargetStatement.IfBody.SetFrom(IfBody);
        TargetStatement.ElseBody = ElseBody;
        return TargetStatement;
    }

    /* A bracketed value, as used by "if", "while" and "switch". */
    private Statement ParseSimpleCondition()
    {
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedConditionStart.CreateOptions());
        }
        Parser.IncrementDataIndex();

        Parser.SkipUntilNonWhitespace(null);
        Statement Condition = _expressionParser.ParseExpression();

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedConditionEnd.CreateOptions());
        }
        Parser.IncrementDataIndex();

        return Condition;
    }

    private WhileStatement ParseWhileStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        Statement Condition = ParseSimpleCondition();

        Parser.SkipUntilNonWhitespace(null);
        StatementCollection Body = ParseVariableLengthStatement(out bool IsBodyBraced);

        WhileStatement TargetStatement = new(Condition)
        {
            IsPairedWithDoStatement = false,
            IsBodyBraced = IsBodyBraced
        };
        TargetStatement.Body.SetFrom(Body);
        return TargetStatement;
    }

    /* "do { ... } while (condition);" keeps its trailing ';', which ParseStatementInternal takes. */
    private WhileStatement ParseDoWhileStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        StatementCollection Body = ParseVariableLengthStatement(out bool IsBodyBraced);

        Parser.SkipUntilNonWhitespace(null);
        if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            || (Parser.ReadIdentifier(null) != KGVL.KEYWORD_WHILE))
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedDoWhileCondition.CreateOptions());
        }

        Parser.SkipUntilNonWhitespace(null);
        Statement Condition = ParseSimpleCondition();

        WhileStatement TargetStatement = new(Condition)
        {
            IsPairedWithDoStatement = true,
            IsBodyBraced = IsBodyBraced
        };
        TargetStatement.Body.SetFrom(Body);
        return TargetStatement;
    }

    private ForStatement ParseForStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedForHeaderStart.CreateOptions());
        }
        Parser.IncrementDataIndex();

        StatementCollection Initializers = ParseForInitializers();
        Statement? Condition = ParseForCondition();
        StatementCollection Iterators = ParseForValues(KGVL.CLOSE_PARENTHESIS);

        Parser.SkipUntilNonWhitespace(null);
        StatementCollection Body = ParseVariableLengthStatement(out bool IsBodyBraced);

        ForStatement TargetStatement = new(Condition)
        {
            IsBodyBraced = IsBodyBraced
        };
        TargetStatement.Initializers.SetFrom(Initializers);
        TargetStatement.Iterators.SetFrom(Iterators);
        TargetStatement.Body.SetFrom(Body);
        return TargetStatement;
    }

    /* A for loop's first part, up to and including its ';': the declaration of the loop's locals, which may
     * declare several, as in "int i = 0, j = 0", or values separated by commas, as in "i = 0, j = 0", or nothing.
     * As in C#, the two cannot be mixed. */
    private StatementCollection ParseForInitializers()
    {
        Parser.SkipUntilNonWhitespace(null);
        SourceFileOrigin Origin = GetCurrentOrigin();
        if (!TryParseVariableDeclaration(out VariableDeclarationStatement? Declaration))
        {
            return ParseForValues(KGVL.SEMICOLON);
        }
        Declaration!.Origin = Origin;
        ReadForPartEnd(KGVL.SEMICOLON, ErrorCreator.ExpectedStatementEnd.CreateOptions(KGVL.SEMICOLON));

        StatementCollection Initializers = new();
        Initializers.AddStatement(Declaration);
        return Initializers;
    }

    /* A for loop's condition, a value, up to and including its ';', or null when it is left out. */
    private Statement? ParseForCondition()
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() == KGVL.SEMICOLON)
        {
            Parser.IncrementDataIndex();
            return null;
        }

        Statement Condition = ParseForValue();
        ReadForPartEnd(KGVL.SEMICOLON, ErrorCreator.ExpectedStatementEnd.CreateOptions(KGVL.SEMICOLON));
        return Condition;
    }

    /* Values separated by commas, up to and including the stopChar which ends them: a for loop's first part when
     * it declares nothing, or its last part. They may be left out, but as in C#, a comma is followed by another
     * value. */
    private StatementCollection ParseForValues(char stopChar)
    {
        StatementCollection Values = new();
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() == stopChar)
        {
            Parser.IncrementDataIndex();
            return Values;
        }

        Values.AddStatement(ParseForValue());
        Parser.SkipUntilNonWhitespace(null);
        while (Parser.GetCharAtDataIndex() == KGVL.COMMA)
        {
            Parser.IncrementDataIndex();
            Values.AddStatement(ParseForValue());
            Parser.SkipUntilNonWhitespace(null);
        }
        ReadForPartEnd(stopChar, ErrorCreator.ExpectedForPartEnd.CreateOptions(stopChar));
        return Values;
    }

    /* One value of a for loop's header, which keeps the line it starts on. */
    private Statement ParseForValue()
    {
        Parser.SkipUntilNonWhitespace(null);
        SourceFileOrigin Origin = GetCurrentOrigin();
        Statement Value = _expressionParser.ParseExpression();
        Value.Origin = Origin;
        return Value;
    }

    /* The stopChar ending a part of a for loop's header, which is reported as the given error when missing. */
    private void ReadForPartEnd(char stopChar, ErrorCreateOptions error)
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != stopChar)
        {
            throw new SourceFileReadException(Parser, error);
        }
        Parser.IncrementDataIndex();
    }

    private ForEachStatement ParseForEachStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedForEachHeaderStart.CreateOptions());
        }
        Parser.IncrementDataIndex();
        Parser.SkipUntilNonWhitespace(null);

        TypeTargetIdentifier ElementType = Parser.ReadTypeTargetIdentifier(
            ErrorCreator.ExpectedForEachElementType.CreateOptions());
        Parser.SkipUntilNonWhitespace(null);

        Identifier ElementName = new(Parser.ReadIdentifier(
            ErrorCreator.ExpectedForEachElementName.CreateOptions()));
        Parser.SkipUntilNonWhitespace(null);

        if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex())
            || (Parser.ReadIdentifier(null) != KGVL.KEYWORD_IN))
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedForEachInKeyword.CreateOptions());
        }

        Parser.SkipUntilNonWhitespace(null);
        Statement EnumeratorProvider = _expressionParser.ParseExpression();

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_PARENTHESIS)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedForEachHeaderEnd.CreateOptions());
        }
        Parser.IncrementDataIndex();

        Parser.SkipUntilNonWhitespace(null);
        StatementCollection Body = ParseVariableLengthStatement(out bool IsBodyBraced);

        ForEachStatement TargetStatement = new(ElementName, EnumeratorProvider)
        {
            /* The "var" keyword leaves the element type to be inferred. */
            ElementType = ((ElementType.Qualifier == null)
                && (ElementType.MainTarget.SourceCodeName == KGVL.KEYWORD_VAR)) ? null : ElementType,
            IsBodyBraced = IsBodyBraced
        };
        TargetStatement.Body.SetFrom(Body);
        return TargetStatement;
    }


    /* Switch statements. The switch used as a value is an expression and lives in ExpressionParser. */
    private SwitchStatement ParseSwitchStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        Statement SwitchTarget = ParseSimpleCondition();

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.OPEN_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedSwitchBodyStart.CreateOptions());
        }
        Parser.IncrementDataIndex();

        SwitchStatement TargetStatement = new(SwitchTarget);
        ParseSwitchCases(TargetStatement);

        Parser.SkipUntilNonWhitespace(null);
        if (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedSwitchBodyEnd.CreateOptions());
        }
        Parser.IncrementDataIndex();

        return TargetStatement;
    }

    private void ParseSwitchCases(SwitchStatement targetStatement)
    {
        Parser.SkipUntilNonWhitespace(null);
        while (Parser.IsMoreDataAvailable && (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET))
        {
            ParseSingleSwitchCase(targetStatement);
            Parser.SkipUntilNonWhitespace(null);
        }
    }

    private void ParseSingleSwitchCase(SwitchStatement targetStatement)
    {
        SwitchCase Case = new();
        Parser.SkipUntilNonWhitespace(null);

        /* A "default" followed by anything but ':' starts the section's first statement, as "default(T)" can. */
        bool IsDefaultCase = false;
        while (IsSwitchLabelAhead())
        {
            string Keyword = Parser.ReadIdentifier(null);
            if (Keyword == KGVL.KEYWORD_DEFAULT)
            {
                if (IsDefaultCase)
                {
                    throw new SourceFileReadException(Parser, ErrorCreator.DuplicateDefaultCase.CreateOptions());
                }
                IsDefaultCase = true;
            }

            Parser.SkipUntilNonWhitespace(null);
            if (Keyword == KGVL.KEYWORD_CASE)
            {
                Case.CaseConditions.AddStatement(_expressionParser.ParseExpression());
            }

            Parser.SkipUntilNonWhitespace(null);
            if (Parser.GetCharAtDataIndex() != KGVL.COLON)
            {
                throw new SourceFileReadException(Parser, ErrorCreator.ExpectedSwitchCaseColon.CreateOptions());
            }
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(null);
        }

        if (IsDefaultCase && (Case.CaseConditions.Count > 0))
        {
            throw new SourceFileReadException(Parser, ErrorCreator.DefaultCaseWithConditions.CreateOptions());
        }

        /* As in C#, a section's statements go on to the next case's label or the end of the switch, whatever
         * the last of them is. That the end of a section cannot be reached is for flow analysis to check. */
        Statement BodyStatement;
        do
        {
            BodyStatement = ParseStatement();
            Case.Body.AddStatement(BodyStatement);
            Parser.SkipUntilNonWhitespace(null);
        } while (Parser.IsMoreDataAvailable
            && (Parser.GetCharAtDataIndex() != KGVL.CLOSE_CURLY_BRACKET)
            && !IsSwitchLabelAhead());

        Case.IsBrokenOutOf = BodyStatement is BreakStatement;

        if (IsDefaultCase)
        {
            targetStatement.DefaultCase.SetFrom(Case.Body);
            return;
        }

        if (Case.CaseConditions.IsEmpty)
        {
            throw new SourceFileReadException(Parser, ErrorCreator.ExpectedSwitchCaseCondition.CreateOptions());
        }

        targetStatement.AddCase(Case);
    }

    /* Whether a case's label starts here: "case", or "default" followed by ':', which unlike "default(T)"
     * cannot begin a statement. The cursor is left where it was. */
    private bool IsSwitchLabelAhead()
    {
        if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()))
        {
            return false;
        }

        int StartIndex = Parser.DataIndex;
        string Keyword = Parser.ReadIdentifier(null);
        Parser.SkipUntilNonWhitespace(null);
        bool IsLabel = (Keyword == KGVL.KEYWORD_CASE)
            || ((Keyword == KGVL.KEYWORD_DEFAULT) && (Parser.GetCharAtDataIndex() == KGVL.COLON));
        Parser.DataIndex = StartIndex;
        return IsLabel;
    }


    /* Everything which is not introduced by a keyword: declarations, assignments, calls and any
     * other value used as a statement on its own. */
    private Statement ParseNonKeywordStatement()
    {
        Parser.SkipUntilNonWhitespace(null);
        if (TryParseVariableDeclaration(out VariableDeclarationStatement? Declaration))
        {
            return Declaration!;
        }
        return _expressionParser.ParseExpression();
    }

    /* A declaration and a value both start with a name, and only what follows the name tells them
     * apart: "Thing a" declares one, while "Thing.a" and "Thing(a)" are values. The type is read
     * speculatively and put back when no name follows it. */
    private bool TryParseVariableDeclaration(out VariableDeclarationStatement? result)
    {
        result = null;
        if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()))
        {
            return false;
        }

        int StartIndex = Parser.DataIndex;
        TypeTargetIdentifier DeclaredType = Parser.ReadTypeTargetIdentifier(null);
        Parser.SkipUntilNonWhitespace(null);

        if (!Parser.IsIdentifierFirstChar(Parser.GetCharAtDataIndex()))
        {
            Parser.DataIndex = StartIndex;
            return false;
        }

        bool IsInferred = (DeclaredType.Qualifier == null)
            && (DeclaredType.MainTarget.SourceCodeName == KGVL.KEYWORD_VAR);
        VariableDeclarationStatement Declaration = new(IsInferred ? null : DeclaredType);

        while (true)
        {
            SourceFileOrigin NameOrigin = GetCurrentOrigin();
            Identifier Name = new(Parser.ReadIdentifier(ErrorCreator.ExpectedVariableName.CreateOptions()));
            Parser.SkipUntilNonWhitespace(null);

            Statement? Value = null;
            if ((Parser.GetCharAtDataIndex() == KGVL.ASSIGNMENT_OPERATOR)
                && !Parser.HasStringAtIndex(Parser.DataIndex, KGVL.OPERATOR_EQUALS))
            {
                Parser.IncrementDataIndex();
                Parser.SkipUntilNonWhitespace(null);
                Value = _expressionParser.ParseExpression();
                Parser.SkipUntilNonWhitespace(null);
            }

            Declaration.Declarations.AddItem(new VariableAssignment(Name, Value) { Origin = NameOrigin });

            if (Parser.GetCharAtDataIndex() != KGVL.COMMA)
            {
                break;
            }
            Parser.IncrementDataIndex();
            Parser.SkipUntilNonWhitespace(null);
        }

        result = Declaration;
        return true;
    }
}
