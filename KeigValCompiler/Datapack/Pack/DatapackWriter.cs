using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using KeigValCompiler.Datapack.Commands;
using KeigValCompiler.Datapack.Naming;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Error;

namespace KeigValCompiler.Datapack.Pack;

/* Writes a datapack's model into its directory, as spec/runtime.md describes: pack.mcmeta, with the project's
 * description and the format the compiler targets as both the oldest and the newest the pack works with;
 * kgvl-build.json, with the compiler's version; each function in the main module, named by the function name
 * provider in the order the model holds them, but for the admin functions, each in the admin module under its
 * plain name; and the load and tick tags of the minecraft namespace, each only when it lists a function. A
 * directory holding kgvl-build.json is emptied first, so that nothing of an older build is left behind, such as a
 * tick tag which would keep running its functions; one which is not empty and does not hold it is not written
 * into, so that the compiler never deletes files it did not write. Nor is one which is, or holds, a directory the
 * code was read from, which emptying it would delete.
 *
 * It names what the commands refer to, as spec/naming.md says, while it writes them: every register is a score of
 * the fake player "#kgvl", in an objective of its own from the objective name provider, the storage is
 * "<namespace>:main", and each generated key of it has a name from the storage key name provider. A register or
 * a key is named when it is first written, and keeps that name. Tables are not written, so none is named.
 *
 * The build's identifier, which the Stopped mark holds, is worked out from the files themselves: every file is
 * made with each place of the identifier holding BUILD_ID_PLACEHOLDER, and the identifier is the first
 * BUILD_ID_LENGTH lowercase hexadecimal digits of the SHA-256 of them all, in the ordinal order of their paths in
 * the datapack's directory, written with '/', each its path in UTF-8, a 0 byte, its length as 8 bytes, least
 * significant first, and its bytes. The files are then made again with the identifier, and written. So the same
 * code and compiler give the same identifier, and any change to any file another. */
internal sealed class DatapackWriter : IDatapackNameResolver
{
    // Static fields.
    private static readonly JsonWriterOptions _jsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /* The most symbolic links a path is followed through, the limit Linux puts on them, beyond which links are
     * taken to make a loop. */
    private const int MAX_FOLLOWED_LINKS = 40;
    private const string CURRENT_DIRECTORY = ".";
    private const string PARENT_DIRECTORY = "..";


    // Private fields.
    private readonly ErrorRepository _errorCreator;
    private readonly CompilerMessageCollection _messages;
    private readonly Dictionary<DatapackFunction, string> _functionNames = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Register, string> _objectives = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<StorageKey, string> _generatedKeys = new(ReferenceEqualityComparer.Instance);

    /* The datapack's name providers, from when it starts being written. */
    private DatapackNames? _names;

    /* The build's identifier, once the files have been hashed. */
    private string? _buildId;


    // Constructors.
    internal DatapackWriter(ErrorRepository errorCreator, CompilerMessageCollection messages)
    {
        _errorCreator = errorCreator ?? throw new ArgumentNullException(nameof(errorCreator));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
    }


    // Internal methods.
    /* Writes the datapack, naming its functions; false when the directory is not the compiler's to write into, or
     * writing failed, which has been reported. The source directories are those the code was read from, as full
     * paths. */
    internal bool Write(DatapackModel model,
        string directory,
        string description,
        string projectNameSpace,
        Version compilerVersion,
        IReadOnlyList<string> sourceDirectories)
    {
        ArgumentNullException.ThrowIfNull(model, nameof(model));
        ArgumentNullException.ThrowIfNull(directory, nameof(directory));
        ArgumentNullException.ThrowIfNull(description, nameof(description));
        ArgumentNullException.ThrowIfNull(projectNameSpace, nameof(projectNameSpace));
        ArgumentNullException.ThrowIfNull(compilerVersion, nameof(compilerVersion));
        ArgumentNullException.ThrowIfNull(sourceDirectories, nameof(sourceDirectories));

        _names = new(projectNameSpace);
        _buildId = null;
        foreach (DatapackFunction Function in model.Functions)
        {
            CheckMacroLines(Function);
            string Name = (Function.AdminName == null) ? _names.Functions.Request()
                : _names.AdminModule + DatapackSyntax.IDENTIFIER_SEPARATOR + Function.AdminName;
            if ((Function.AdminName != null) && _functionNames.ContainsValue(Name))
            {
                throw new InvalidOperationException($"Two admin functions are named \"{Function.AdminName}\".");
            }
            _functionNames.Add(Function, Name);
        }

        List<(string Path, byte[] Content)>? Files = MakeFiles(model, description, projectNameSpace,
            compilerVersion);
        if (Files == null)
        {
            return false;
        }
        _buildId = ComputeBuildId(Files);
        Files = MakeFiles(model, description, projectNameSpace, compilerVersion)!;

        try
        {
            if (!PrepareDirectory(directory, sourceDirectories))
            {
                return false;
            }
            foreach ((string FilePath, byte[] Content) in Files)
            {
                string FullPath = Path.Combine(directory, FilePath.Replace(DatapackSyntax.PATH_SEPARATOR,
                    Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(FullPath)!);
                File.WriteAllBytes(FullPath, Content);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _messages.AddError(_errorCreator.DataPackWriteFailed.CreateOptions(directory, e.Message),
                CompilerMessageLocation.None, null);
            return false;
        }
        return true;
    }


    // Private static methods.
    /* A file of one JSON object, which the action fills. */
    private static byte[] MakeJson(Action<Utf8JsonWriter> writeContent)
    {
        using MemoryStream Stream = new();
        using (Utf8JsonWriter Writer = new(Stream, _jsonOptions))
        {
            Writer.WriteStartObject();
            writeContent(Writer);
            Writer.WriteEndObject();
        }
        return Stream.ToArray();
    }

    /* Where in the datapack's directory a definable item of a kind is written, by its identifier, as a path
     * written with '/': in the directory of its namespace, then of its kind, at its path, with the kind's
     * extension. */
    private static string GetItemPath(string identifier, string kindDirectory, string extension)
    {
        int Separator = identifier.IndexOf(DatapackSyntax.IDENTIFIER_SEPARATOR);
        string NameSpace = identifier[..Separator];
        string ItemPath = identifier[(Separator + 1)..];
        return string.Join(DatapackSyntax.PATH_SEPARATOR, DatapackSyntax.DATA_DIRECTORY, NameSpace, kindDirectory,
            ItemPath) + extension;
    }

    /* The build's identifier: the start of the SHA-256 of the files, in the ordinal order of their paths, each its
     * path, a 0 byte, its length and its bytes. */
    private static string ComputeBuildId(List<(string Path, byte[] Content)> files)
    {
        using IncrementalHash Hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] Length = new byte[sizeof(long)];
        foreach ((string FilePath, byte[] Content) in files.OrderBy(file => file.Path, StringComparer.Ordinal))
        {
            Hash.AppendData(Encoding.UTF8.GetBytes(FilePath));
            Hash.AppendData(new byte[] { 0 });
            BinaryPrimitives.WriteInt64LittleEndian(Length, Content.Length);
            Hash.AppendData(Length);
            Hash.AppendData(Content);
        }
        return Convert.ToHexStringLower(Hash.GetHashAndReset())[..DatapackSyntax.BUILD_ID_LENGTH];
    }

    /* A directory's path as the system reaches it, so that two paths which reach one directory are the same: each
     * symbolic link on it followed in turn, as realpath follows them, a relative target taken from the directory
     * holding the link, and ".." leaving the directory reached so far, which the text before it need not name when
     * that is a link. Null when more than MAX_FOLLOWED_LINKS links are followed, as a loop of them makes it. */
    private static string? FollowLinks(string directory)
    {
        string FullPath = Path.GetFullPath(directory);
        string Reached = Path.GetPathRoot(FullPath)!;
        LinkedList<string> Parts = new(SplitPath(FullPath[Reached.Length..]));
        int FollowedCount = 0;
        while (Parts.First != null)
        {
            string Part = Parts.First.Value;
            Parts.RemoveFirst();
            if ((Part.Length == 0) || (Part == CURRENT_DIRECTORY))
            {
                continue;
            }
            if (Part == PARENT_DIRECTORY)
            {
                Reached = Path.GetDirectoryName(Reached) ?? Reached;
                continue;
            }

            string Next = Path.Combine(Reached, Part);
            string? Target = new DirectoryInfo(Next).LinkTarget;
            if (Target == null)
            {
                Reached = Next;
                continue;
            }
            FollowedCount++;
            if (FollowedCount > MAX_FOLLOWED_LINKS)
            {
                return null;
            }
            if (Path.IsPathRooted(Target))
            {
                Reached = Path.GetPathRoot(Target)!;
                Target = Target[Reached.Length..];
            }
            string[] TargetParts = SplitPath(Target);
            for (int Index = TargetParts.Length - 1; Index >= 0; Index--)
            {
                Parts.AddFirst(TargetParts[Index]);
            }
        }
        return Reached;
    }

    /* The names a path is made of, between its separators. */
    private static string[] SplitPath(string path)
    {
        return path.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar });
    }

    /* Refuses a macro line in a plain function, which no call gives arguments, before anything is written. */
    private static void CheckMacroLines(DatapackFunction function)
    {
        if (!function.IsMacro && function.Commands.Any(command => command is MacroLineCommand))
        {
            throw new InvalidOperationException($"The function made from \"{function.Origin}\" holds a macro line, "
                + "but is not a macro function, which no call gives arguments.");
        }
    }

    /* Whether a directory is another one, or is inside it, both with their links followed. Case is ignored, since
     * on some systems names differing only in case are one directory, and refusing a directory which is not one
     * the code was read from is safer than emptying one which is. */
    private static bool IsSameOrInside(string directory, string other)
    {
        string Outer = Path.TrimEndingDirectorySeparator(other);
        return directory.Equals(Outer, StringComparison.OrdinalIgnoreCase)
            || directory.StartsWith(Outer + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }


    // Private methods.
    /* Makes the directory ready to be written into: made when it does not exist, and emptied when it holds the
     * compiler's own build file, which is deleted last, so that a directory which could not be emptied is still
     * known to be the compiler's. False when it is, or holds, a source directory, or holds files the compiler did
     * not write, which is reported. */
    private bool PrepareDirectory(string directory, IReadOnlyList<string> sourceDirectories)
    {
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
            return true;
        }
        string? Followed = FollowLinks(directory);
        if (Followed == null)
        {
            _messages.AddError(_errorCreator.DataPackDirectoryLinkLoop.CreateOptions(directory, MAX_FOLLOWED_LINKS),
                CompilerMessageLocation.None, null);
            return false;
        }
        foreach (string Source in sourceDirectories)
        {
            string? FollowedSource = FollowLinks(Source);
            if (FollowedSource == null)
            {
                _messages.AddError(_errorCreator.DataPackDirectoryLinkLoop.CreateOptions(Source, MAX_FOLLOWED_LINKS),
                    CompilerMessageLocation.None, null);
                return false;
            }
            if (IsSameOrInside(FollowedSource, Followed))
            {
                _messages.AddError(_errorCreator.DataPackDirectoryHoldsCode.CreateOptions(directory, Source),
                    CompilerMessageLocation.None, null);
                return false;
            }
        }
        if (!Directory.EnumerateFileSystemEntries(directory).Any())
        {
            return true;
        }
        string BuildFile = Path.Combine(directory, DatapackSyntax.BUILD_FILE);
        if (!File.Exists(BuildFile))
        {
            _messages.AddError(_errorCreator.DataPackDirectoryNotOwn.CreateOptions(directory,
                DatapackSyntax.BUILD_FILE), CompilerMessageLocation.None, null);
            return false;
        }

        foreach (string Entry in Directory.EnumerateFiles(directory)
            .Where(path => Path.GetFileName(path) != DatapackSyntax.BUILD_FILE))
        {
            File.Delete(Entry);
        }
        foreach (string Subdirectory in Directory.EnumerateDirectories(directory))
        {
            Directory.Delete(Subdirectory, true);
        }
        File.Delete(BuildFile);
        return true;
    }

    /* The datapack's files, by their paths in its directory, written with '/', in the order they are written:
     * pack.mcmeta, kgvl-build.json first, so that a directory written only in part is still known to be the
     * compiler's, then each function and the tags. Null when the names in a message make it longer than the game
     * reads, which has been reported. */
    private List<(string Path, byte[] Content)>? MakeFiles(DatapackModel model,
        string description,
        string projectNameSpace,
        Version compilerVersion)
    {
        List<(string Path, byte[] Content)> Files = new()
        {
            (DatapackSyntax.PACK_META_FILE, MakeJson(writer =>
            {
                writer.WriteStartObject(DatapackSyntax.KEY_PACK);
                writer.WriteString(DatapackSyntax.KEY_DESCRIPTION, description);
                writer.WriteNumber(DatapackSyntax.KEY_MIN_FORMAT, DatapackSyntax.PACK_FORMAT);
                writer.WriteNumber(DatapackSyntax.KEY_MAX_FORMAT, DatapackSyntax.PACK_FORMAT);
                writer.WriteEndObject();
            })),
            (DatapackSyntax.BUILD_FILE, MakeJson(
                writer => writer.WriteString(DatapackSyntax.KEY_COMPILER_VERSION, compilerVersion.ToString())))
        };
        foreach (DatapackFunction Function in model.Functions)
        {
            byte[]? Content = MakeFunction(Function, projectNameSpace);
            if (Content == null)
            {
                return null;
            }
            Files.Add((GetItemPath(GetFunctionName(Function), DatapackSyntax.FUNCTION_DIRECTORY,
                DatapackSyntax.FUNCTION_EXTENSION), Content));
        }
        AddTag(Files, DatapackSyntax.LOAD_TAG, model.LoadFunctions);
        AddTag(Files, DatapackSyntax.TICK_TAG, model.TickFunctions);
        return Files;
    }

    /* A function's file: each of its commands on a line of its own, in UTF-8. Null when the names in a message
     * make it longer than the game reads, which is reported. */
    private byte[]? MakeFunction(DatapackFunction function, string projectNameSpace)
    {
        StringBuilder Text = new();
        foreach (DatapackCommand Command in function.Commands)
        {
            try
            {
                Text.Append(Command.Write(this)).Append(DatapackSyntax.LINE_SEPARATOR);
            }
            catch (MessageTooLongException e)
            {
                _messages.AddError(_errorCreator.DataPackMessageTooLong.CreateOptions(function.Origin, e.Length,
                    e.MaxLength, projectNameSpace), CompilerMessageLocation.None, null);
                return null;
            }
        }
        return new UTF8Encoding(false).GetBytes(Text.ToString());
    }

    /* A function tag of the minecraft namespace, listing functions in the order they run, when it lists any. As
     * it does not replace what other packs list, every pack's functions run. */
    private void AddTag(List<(string Path, byte[] Content)> files, string tag, List<DatapackFunction> functions)
    {
        if (functions.Count == 0)
        {
            return;
        }
        string Identifier = DatapackSyntax.MINECRAFT_NAMESPACE + DatapackSyntax.IDENTIFIER_SEPARATOR + tag;
        string FilePath = GetItemPath(Identifier, DatapackSyntax.TAGS_DIRECTORY + DatapackSyntax.PATH_SEPARATOR
            + DatapackSyntax.FUNCTION_DIRECTORY, DatapackSyntax.JSON_EXTENSION);
        files.Add((FilePath, MakeJson(writer =>
        {
            writer.WriteStartArray(DatapackSyntax.KEY_VALUES);
            foreach (DatapackFunction Function in functions)
            {
                writer.WriteStringValue(GetFunctionName(Function));
            }
            writer.WriteEndArray();
        })));
    }

    /* The name providers, which exist only once writing has started. */
    private DatapackNames GetNames()
    {
        return _names ?? throw new InvalidOperationException("Names are given only while a datapack is written.");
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

    public string GetScoreHolder(Register register)
    {
        ArgumentNullException.ThrowIfNull(register, nameof(register));
        return DatapackSyntax.SCORE_HOLDER;
    }

    public string GetObjective(Register register)
    {
        ArgumentNullException.ThrowIfNull(register, nameof(register));

        if (!_objectives.TryGetValue(register, out string? Name))
        {
            Name = GetNames().Objectives.Request();
            _objectives.Add(register, Name);
        }
        return Name;
    }

    public string GetTableIdentifier(ProviderTable table)
    {
        throw new NotImplementedException($"The table \"{table}\" is referred to, but the writer writes no "
            + "number provider files, so no table has an identifier.");
    }

    public string GetMainStorage() => GetNames().MainStorage;

    public string GetStorageKey(StorageKey key)
    {
        ArgumentNullException.ThrowIfNull(key, nameof(key));

        if (!key.IsGenerated)
        {
            return key.FixedName!;
        }
        if (!_generatedKeys.TryGetValue(key, out string? Name))
        {
            Name = GetNames().StorageKeys.Request();
            _generatedKeys.Add(key, Name);
        }
        return Name;
    }

    public string GetStorageRoot(StorageKey root) => GetStorageKey(root);

    /* The placeholder while the files are made to be hashed, and the identifier once they have been. */
    public string GetBuildId() => _buildId ?? DatapackSyntax.BUILD_ID_PLACEHOLDER;
}
