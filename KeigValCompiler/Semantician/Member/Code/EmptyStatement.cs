using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KeigValCompiler.Semantician.Member.Code;

internal class EmptyStatement : Statement
{
    // Internal fields.
    /* Whether a block comes right after the ';', as in "while (c) ; { ... }", where the block was likely meant to
     * be the loop's body. */
    internal bool IsFollowedByBlock { get; set; } = false;


    // Inherited fields.
    internal override IEnumerable<Statement> Children => Array.Empty<Statement>();
}