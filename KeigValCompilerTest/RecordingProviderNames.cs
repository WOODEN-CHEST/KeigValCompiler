using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompilerTest;

/* TestProviderNames' names, recording every register and table it is asked to name, so that a test can see
 * which a program touches: printing each of its commands, and each of its loops' conditions, names every
 * register read or written and every table looked up, and a table reads its index register. */
internal sealed class RecordingProviderNames : IProviderNameResolver
{
    // Internal fields.
    internal Dictionary<int, Register> Registers { get; } = new();
    internal HashSet<ProviderTable> Tables { get; } = new();


    // Private fields.
    private readonly TestProviderNames _names = new();


    // Internal methods.
    /* Prints every command of a program, and of its loops' bodies, and its loops' conditions. */
    internal void Record(ProviderProgram program)
    {
        ArgumentNullException.ThrowIfNull(program, nameof(program));
        foreach (ProgramStep Step in program.Steps)
        {
            if (Step is AssignStep Assignment)
            {
                Assignment.ToCommand(this);
            }
            else if (Step is LoopStep Loop)
            {
                Loop.Condition.ToText(ProviderTextFormat.Snbt, this);
                Record(Loop.Body);
            }
        }
    }


    // Inherited methods.
    public string GetScoreHolder(Register register)
    {
        Registers[register.Index] = register;
        return _names.GetScoreHolder(register);
    }

    public string GetObjective(Register register)
    {
        Registers[register.Index] = register;
        return _names.GetObjective(register);
    }

    public string GetTableIdentifier(ProviderTable table)
    {
        Tables.Add(table);
        Registers[table.Index.Index] = table.Index;
        return _names.GetTableIdentifier(table);
    }
}
