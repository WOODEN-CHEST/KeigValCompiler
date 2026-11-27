namespace KeigValCompiler.Semantician.Binding;

/* What overload resolution found: every candidate which applies, and the best of them, which is null when none
 * applies, or when more than one does and none is better than all the others, which is ambiguous. */
internal sealed record OverloadResult<T>(T? Best, IReadOnlyList<T> Applicable) where T : class
{
    // Internal fields.
    internal bool IsAmbiguous => (Best == null) && (Applicable.Count > 1);
}
