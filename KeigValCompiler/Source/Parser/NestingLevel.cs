namespace KeigValCompiler.Source.Parser;

/* A depth of nesting to come back to, which disposing does. Held in a "using", it leaves the levels entered
 * after it however the parser leaves the code reading them, by returning or by an error unwinding to a
 * recovery point, so that the depth stays right after recovery. */
internal readonly struct NestingLevel : IDisposable
{
    // Private fields.
    private readonly NestingDepth _nesting;
    private readonly int _depth;


    // Constructors.
    internal NestingLevel(NestingDepth nesting, int depth)
    {
        _nesting = nesting ?? throw new ArgumentNullException(nameof(nesting));
        _depth = depth;
    }


    // Inherited methods.
    public void Dispose()
    {
        _nesting.Restore(_depth);
    }
}
