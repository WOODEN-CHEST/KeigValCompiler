using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KeigValCompiler.Semantician.Member.Code;

internal class IfStatement : ConditionalStatement
{
    // Internal fields.
    /* Whether the body, and the "else" body if there is one, are written in braces, rather than as a single
     * statement, which C# checks further. */
    internal bool IsIfBodyBraced { get; set; } = false;
    internal bool IsElseBodyBraced { get; set; } = false;


    // Constructors.
    public IfStatement(Statement condition) : base(condition) { }
}