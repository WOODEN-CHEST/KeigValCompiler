using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KeigValCompiler.Semantician.Member.Code;

internal class ForStatement : Statement
{
    // Internal fields.
    /* The first part, in the order written: the declaration of the loop's locals alone, or values standing as
     * statements. Empty when the part is left out. */
    internal StatementCollection Initializers { get; } = new();

    /* Null when the condition is left out. */
    internal Statement? Condition { get; set; }

    /* The last part, in the order written: values standing as statements. Empty when the part is left out. */
    internal StatementCollection Iterators { get; } = new();
    internal StatementCollection Body { get; } = new();

    /* Whether the body is written in braces, rather than as a single statement, which C# checks further. */
    internal bool IsBodyBraced { get; set; } = false;


    // Constructors.
    internal ForStatement(Statement? condition)
    {
        Condition = condition;
    }


    // Inherited fields.
    internal override IEnumerable<Statement> Children => Initializers
        .Concat((Condition == null) ? Array.Empty<Statement>() : new Statement[] { Condition })
        .Concat(Iterators).Concat(Body);


    // Inherited methods.
    internal override void TransformChildren(Func<Statement, Statement> transform)
    {
        Initializers.TransformAll(transform);
        if (Condition != null)
        {
            Condition = transform(Condition);
        }
        Iterators.TransformAll(transform);
        Body.TransformAll(transform);
    }
}
