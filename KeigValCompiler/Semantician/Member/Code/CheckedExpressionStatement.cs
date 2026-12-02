namespace KeigValCompiler.Semantician.Member.Code;

/* "checked(value)" or "unchecked(value)": the value, its integer arithmetic made checked, so that an overflow
 * throws, or unchecked, so that it wraps around. */
internal class CheckedExpressionStatement : Statement
{
    // Fields.
    internal Statement Value { get; set; }

    /* Whether it is written "checked", as opposed to "unchecked". */
    internal bool IsChecked { get; set; }


    // Constructors.
    internal CheckedExpressionStatement(Statement value, bool isChecked)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
        IsChecked = isChecked;
    }


    // Inherited fields.
    internal override IEnumerable<Statement> Children => new Statement[] { Value };


    // Inherited methods.
    internal override void TransformChildren(Func<Statement, Statement> transform)
    {
        Value = transform(Value);
    }
}
