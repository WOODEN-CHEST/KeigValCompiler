namespace KeigValCompiler.Datapack.Naming;

/* Hands out names of one kind, as spec/naming.md describes: each from a counter of its own, starting at 0, which
 * the kind writes as a name, a smaller value never as a longer name. Requesting a name takes the counter's and
 * moves the counter on; peeking takes it and leaves the counter as it is. */
internal sealed class NameProvider
{
    // Private fields.
    private readonly Func<long, string> _format;
    private long _counter = 0;


    // Constructors.
    internal NameProvider(Func<long, string> format)
    {
        _format = format ?? throw new ArgumentNullException(nameof(format));
    }


    // Internal methods.
    internal string Request()
    {
        string Name = _format(_counter);
        _counter++;
        return Name;
    }

    internal string Peek()
    {
        return _format(_counter);
    }
}
