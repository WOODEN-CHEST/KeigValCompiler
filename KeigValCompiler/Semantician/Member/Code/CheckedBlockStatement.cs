namespace KeigValCompiler.Semantician.Member.Code;

/* "checked { ... }" or "unchecked { ... }": a block, whose locals belong to it alone, as any block's do, and whose
 * integer arithmetic is made checked, so that an overflow throws, or unchecked, so that it wraps around. */
internal class CheckedBlockStatement : Statement
{
    // Fields.
    internal StatementCollection Body { get; } = new();

    /* Whether it is written "checked", as opposed to "unchecked". */
    internal bool IsChecked { get; set; }


    // Constructors.
    internal CheckedBlockStatement(bool isChecked)
    {
        IsChecked = isChecked;
    }


    // Inherited fields.
    internal override IEnumerable<Statement> Children => Body;


    // Inherited methods.
    internal override void TransformChildren(Func<Statement, Statement> transform)
    {
        Body.TransformAll(transform);
    }
}
