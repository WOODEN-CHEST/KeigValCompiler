namespace KeigValCompiler.Datapack.NumberProviders;

/* The registers' values in one run of providers or programs, and what the run counted: the provider nodes
 * evaluated and the commands run, which measure what it would cost in game, and the errors predicates
 * swallowed, which the game reads as 0. A register read before anything set it means a broken program, so it
 * throws, where the game would read 0. */
internal sealed class EvaluationContext
{
    // Internal fields.
    internal long NodeCount => _nodeCount;

    /* Assignments run, and loop conditions tested, each of which is a command in game. */
    internal long CommandCount => _commandCount;

    internal int SwallowedErrorCount { get; private set; }

    /* What the first swallowed error was, for whatever reports it. */
    internal string? FirstSwallowedError { get; private set; }


    // Private fields.
    /* Each register's value and whether it has one, under the register's index, which is what makes a read
     * cheap enough for the millions a test runs. */
    private int[] _values = Array.Empty<int>();
    private bool[] _isSet = Array.Empty<bool>();
    private long _nodeCount;
    private long _commandCount;


    // Internal methods.
    internal int Read(Register register)
    {
        int Index = register.Index;
        if ((Index >= _isSet.Length) || !_isSet[Index])
        {
            throw new InvalidOperationException(
                $"The register \"{register}\" was read before anything set it.");
        }
        return _values[Index];
    }

    internal void Write(Register register, int value)
    {
        ArgumentNullException.ThrowIfNull(register, nameof(register));
        if (register.Index >= _values.Length)
        {
            int Length = Math.Max(register.Index + 1, _values.Length * 2);
            Array.Resize(ref _values, Length);
            Array.Resize(ref _isSet, Length);
        }
        _values[register.Index] = value;
        _isSet[register.Index] = true;
    }

    internal bool IsSet(Register register) => (register.Index < _isSet.Length) && _isSet[register.Index];

    internal void CountNode() => _nodeCount++;

    internal void CountNodes(int count) => _nodeCount += count;

    internal void CountCommand() => _commandCount++;

    internal void RecordSwallowedError(ProviderFailureException error)
    {
        ArgumentNullException.ThrowIfNull(error, nameof(error));
        SwallowedErrorCount++;
        FirstSwallowedError ??= error.Message;
    }
}
