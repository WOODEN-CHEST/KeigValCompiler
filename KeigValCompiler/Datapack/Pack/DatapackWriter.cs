using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Naming;
using KeigValCompiler.Error;

namespace KeigValCompiler.Datapack.Pack;

/* Writes a datapack's model into its directory, as spec/runtime.md describes: pack.mcmeta, with the project's
 * description and the format the compiler targets as both the oldest and the newest the pack works with;
 * kgvl-build.json, with the compiler's version; each function in the main module, named by the function name
 * provider in the order the model holds them; and the load and tick tags of the minecraft namespace, each only
 * when it lists a function. A directory holding kgvl-build.json is emptied first, so that nothing of an older
 * build is left behind, such as a tick tag which would keep running its functions; one which is not empty and does
 * not hold it is not written into, so that the compiler never deletes files it did not write. */
internal sealed class DatapackWriter : IDatapackNameResolver
{
    // Static fields.
    private static readonly JsonWriterOptions _jsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };


    // Private fields.
    private readonly ErrorRepository _errorCreator;
    private readonly CompilerMessageCollection _messages;
    private readonly Dictionary<DatapackFunction, string> _functionNames = new(ReferenceEqualityComparer.Instance);


    // Constructors.
    internal DatapackWriter(ErrorRepository errorCreator, CompilerMessageCollection messages)
    {
        _errorCreator = errorCreator ?? throw new ArgumentNullException(nameof(errorCreator));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
    }


    // Internal methods.
    /* Writes the datapack, naming its functions; false when the directory is not the compiler's to write into, or
     * writing failed, which has been reported. */
    internal bool Write(DatapackModel model,
        string directory,
        string description,
        string projectNameSpace,
        Version compilerVersion)
    {
        ArgumentNullException.ThrowIfNull(model, nameof(model));
        ArgumentNullException.ThrowIfNull(directory, nameof(directory));
        ArgumentNullException.ThrowIfNull(description, nameof(description));
        ArgumentNullException.ThrowIfNull(projectNameSpace, nameof(projectNameSpace));
        ArgumentNullException.ThrowIfNull(compilerVersion, nameof(compilerVersion));

        DatapackNames Names = new(projectNameSpace);
        foreach (DatapackFunction Function in model.Functions)
        {
            _functionNames.Add(Function, Names.Functions.Request());
        }

        try
        {
            if (!PrepareDirectory(directory))
            {
                return false;
            }
            WriteJson(Path.Combine(directory, DatapackSyntax.PACK_META_FILE), writer =>
            {
                writer.WriteStartObject(DatapackSyntax.KEY_PACK);
                writer.WriteString(DatapackSyntax.KEY_DESCRIPTION, description);
                writer.WriteNumber(DatapackSyntax.KEY_MIN_FORMAT, DatapackSyntax.PACK_FORMAT);
                writer.WriteNumber(DatapackSyntax.KEY_MAX_FORMAT, DatapackSyntax.PACK_FORMAT);
                writer.WriteEndObject();
            });
            WriteJson(Path.Combine(directory, DatapackSyntax.BUILD_FILE),
                writer => writer.WriteString(DatapackSyntax.KEY_COMPILER_VERSION, compilerVersion.ToString()));
            foreach (DatapackFunction Function in model.Functions)
            {
                WriteFunction(directory, Function);
            }
            WriteTag(directory, DatapackSyntax.LOAD_TAG, model.LoadFunctions);
            WriteTag(directory, DatapackSyntax.TICK_TAG, model.TickFunctions);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _messages.AddError(_errorCreator.DataPackWriteFailed.CreateOptions(directory, e.Message),
                CompilerMessageLocation.None, null);
            return false;
        }
        return true;
    }


    // Inherited methods.
    public string GetFunctionName(DatapackFunction function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));

        if (!_functionNames.TryGetValue(function, out string? Name))
        {
            throw new InvalidOperationException($"The function made from \"{function.Origin}\" is referred to, but "
                + "is not among the datapack's functions.");
        }
        return Name;
    }


    // Private static methods.
    /* A file written as one JSON object, which the action fills. */
    private static void WriteJson(string path, Action<Utf8JsonWriter> writeContent)
    {
        using MemoryStream Stream = new();
        using (Utf8JsonWriter Writer = new(Stream, _jsonOptions))
        {
            Writer.WriteStartObject();
            writeContent(Writer);
            Writer.WriteEndObject();
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Stream.ToArray());
    }

    /* Where in the datapack a definable item of a kind is written, by its identifier: in the directory of its
     * namespace, then of its kind, at its path, with the kind's extension. */
    private static string GetItemPath(string directory, string identifier, string kindDirectory, string extension)
    {
        int Separator = identifier.IndexOf(DatapackSyntax.IDENTIFIER_SEPARATOR);
        string NameSpace = identifier[..Separator];
        string ItemPath = identifier[(Separator + 1)..].Replace(DatapackSyntax.PATH_SEPARATOR,
            Path.DirectorySeparatorChar);
        return Path.Combine(directory, DatapackSyntax.DATA_DIRECTORY, NameSpace, kindDirectory, ItemPath)
            + extension;
    }


    // Private methods.
    /* Makes the directory ready to be written into: made when it does not exist, and emptied when it holds the
     * compiler's own build file. False when it holds other files, which is reported. */
    private bool PrepareDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
            return true;
        }
        if (!Directory.EnumerateFileSystemEntries(directory).Any())
        {
            return true;
        }
        if (!File.Exists(Path.Combine(directory, DatapackSyntax.BUILD_FILE)))
        {
            _messages.AddError(_errorCreator.DataPackDirectoryNotOwn.CreateOptions(directory,
                DatapackSyntax.BUILD_FILE), CompilerMessageLocation.None, null);
            return false;
        }

        foreach (string Entry in Directory.EnumerateFiles(directory))
        {
            File.Delete(Entry);
        }
        foreach (string Subdirectory in Directory.EnumerateDirectories(directory))
        {
            Directory.Delete(Subdirectory, true);
        }
        return true;
    }

    /* A function's file: each of its commands on a line of its own. */
    private void WriteFunction(string directory, DatapackFunction function)
    {
        StringBuilder Text = new();
        foreach (DatapackCommand Command in function.Commands)
        {
            Text.Append(Command.Write(this)).Append(DatapackSyntax.LINE_SEPARATOR);
        }
        string FilePath = GetItemPath(directory, GetFunctionName(function), DatapackSyntax.FUNCTION_DIRECTORY,
            DatapackSyntax.FUNCTION_EXTENSION);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, Text.ToString(), new UTF8Encoding(false));
    }

    /* A function tag of the minecraft namespace, listing functions in the order they run, when it lists any. As
     * it does not replace what other packs list, every pack's functions run. */
    private void WriteTag(string directory, string tag, List<DatapackFunction> functions)
    {
        if (functions.Count == 0)
        {
            return;
        }
        string Identifier = DatapackSyntax.MINECRAFT_NAMESPACE + DatapackSyntax.IDENTIFIER_SEPARATOR + tag;
        string FilePath = GetItemPath(directory, Identifier, Path.Combine(DatapackSyntax.TAGS_DIRECTORY,
            DatapackSyntax.FUNCTION_DIRECTORY), DatapackSyntax.JSON_EXTENSION);
        WriteJson(FilePath, writer =>
        {
            writer.WriteStartArray(DatapackSyntax.KEY_VALUES);
            foreach (DatapackFunction Function in functions)
            {
                writer.WriteStringValue(GetFunctionName(Function));
            }
            writer.WriteEndArray();
        });
    }
}
