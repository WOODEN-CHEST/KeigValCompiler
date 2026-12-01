namespace KeigValCompiler.Semantician.Binding;

/* What overload resolution found for a call: how the arguments go to each candidate, in the form kept for it, with
 * why each which cannot take them cannot; the best of those which can, or null; and when more than one can and
 * none is better than all the others, the ones no other is better than, which the call is ambiguous between. */
internal sealed record CallResolution(
    ArgumentMatch? Best,
    IReadOnlyList<ArgumentMatch> Results,
    IReadOnlyList<ArgumentMatch> Ambiguous)
{
    // Internal fields.
    internal bool IsAmbiguous => (Best == null) && (Ambiguous.Count > 1);
}
