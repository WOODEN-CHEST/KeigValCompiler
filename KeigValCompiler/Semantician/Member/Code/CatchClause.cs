using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KeigValCompiler.Semantician.Member.Code;

/* One "catch" clause of a "try" statement. A clause with no exception type, written "catch" alone, catches every
 * exception. */
internal class CatchClause
{
    // Fields.
    internal TypeTargetIdentifier? ExceptionType { get; set; }
    internal Statement? WhenCondition { get; set; }
    internal Identifier? ExceptionIdentifier { get; set; } = null;
    internal StatementCollection Body { get; } = new();

    internal bool IsGeneral => ExceptionType == null;


    // Constructors.
    internal CatchClause(TypeTargetIdentifier? exceptionType)
    {
        ExceptionType = exceptionType;
    }
}