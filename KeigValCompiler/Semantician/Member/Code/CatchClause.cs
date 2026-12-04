using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KeigValCompiler.Semantician.Member.Code;

/* One "catch" clause of a "try" statement. A clause with neither an exception type nor a "when" condition, written
 * "catch" alone, catches every exception; one with a condition lets through what the condition refuses, even with
 * no type. */
internal class CatchClause
{
    // Fields.
    internal TypeTargetIdentifier? ExceptionType { get; set; }
    internal Statement? WhenCondition { get; set; }
    internal Identifier? ExceptionIdentifier { get; set; } = null;
    internal StatementCollection Body { get; } = new();

    internal bool IsCatchAll => (ExceptionType == null) && (WhenCondition == null);


    // Constructors.
    internal CatchClause(TypeTargetIdentifier? exceptionType)
    {
        ExceptionType = exceptionType;
    }
}