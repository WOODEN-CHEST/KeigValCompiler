using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Datapack.Pack;

/* What the commands of a datapack's model use which the datapack has to make and remove: every register, whose
 * objective has to exist before its score is used, and every key at the root of the main storage, under which
 * the datapack keeps data. Each is listed once, in the order the commands first name it, function by function,
 * a fixed key by its name and a generated one by itself. They are found by writing every command through this
 * resolver, which records what it is asked to name, so that nothing a command writes is left out; the names it
 * gives are placeholders, as only what is named counts. A table counts as its index register, which its file
 * reads. */
internal sealed class DatapackUses : IDatapackNameResolver
{
    // Static fields.
    /* What everything is named, a name and an identifier which every command takes. */
    private const string PLACEHOLDER_NAME = "kgvl";
    private const string PLACEHOLDER_IDENTIFIER = "kgvl:kgvl";


    // Internal fields.
    internal IReadOnlyList<Register> Registers => _registers;
    internal IReadOnlyList<StorageKey> StorageRoots => _storageRoots;


    // Private fields.
    private readonly List<Register> _registers = new();
    private readonly HashSet<Register> _listedRegisters = new(ReferenceEqualityComparer.Instance);
    private readonly List<StorageKey> _storageRoots = new();
    private readonly HashSet<StorageKey> _listedStorageRoots = new();


    // Constructors.
    internal DatapackUses(DatapackModel model)
    {
        ArgumentNullException.ThrowIfNull(model, nameof(model));
        foreach (DatapackFunction Function in model.Functions)
        {
            foreach (DatapackCommand Command in Function.Commands)
            {
                Command.Write(this);
            }
        }
    }


    // Private methods.
    private void ListRegister(Register register)
    {
        ArgumentNullException.ThrowIfNull(register, nameof(register));
        if (_listedRegisters.Add(register))
        {
            _registers.Add(register);
        }
    }


    // Inherited methods.
    public string GetFunctionName(DatapackFunction function) => PLACEHOLDER_IDENTIFIER;

    public string GetScoreHolder(Register register)
    {
        ListRegister(register);
        return PLACEHOLDER_NAME;
    }

    public string GetObjective(Register register)
    {
        ListRegister(register);
        return PLACEHOLDER_NAME;
    }

    public string GetTableIdentifier(ProviderTable table)
    {
        ArgumentNullException.ThrowIfNull(table, nameof(table));
        ListRegister(table.Index);
        return PLACEHOLDER_IDENTIFIER;
    }

    public string GetMainStorage() => PLACEHOLDER_IDENTIFIER;

    public string GetStorageKey(StorageKey key) => PLACEHOLDER_NAME;

    public string GetBuildId() => DatapackSyntax.BUILD_ID_PLACEHOLDER;

    public string GetStorageRoot(StorageKey root)
    {
        ArgumentNullException.ThrowIfNull(root, nameof(root));
        if (_listedStorageRoots.Add(root))
        {
            _storageRoots.Add(root);
        }
        return PLACEHOLDER_NAME;
    }
}
