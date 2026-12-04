using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using KeigValCompiler.Error;

namespace KeigValCompiler.Main.Project;

/* Reads a project's settings, as spec/kgvl-project-json.md and spec/arguments.md describe them: from the project's
 * file, kgvl-project.json in its directory, when there is one, a JSON object which may hold comments, and from
 * the command line, an argument of which overrides the file's value. Without the file, the command line has to
 * give every mandatory setting. Each value is checked, and a mistake is reported as a project's message saying
 * where the value was given: in the file, at its line, or on the command line, by the argument. A relative output
 * directory is taken from the project's directory when the file gives it, and from the working directory when the
 * command line does. */
internal sealed class ProjectSettingsReader
{
    // Static fields.
    /* Characters no directory's name can hold on some system the datapack may be copied to. */
    private const string PATH_FORBIDDEN_CHARACTERS = "<>:\"/\\|?*";
    private const string CURRENT_DIRECTORY = ".";
    private const string PARENT_DIRECTORY = "..";
    private const int UTF8_BYTE_ORDER_MARK_LENGTH = 3;

    /* What System.Text.Json writes before the place it appends to a mistake's message, which counts lines from
     * zero, where messages count them from one, and is left out of the message. */
    private const string JSON_POSITION_START = " LineNumber: ";

    /* What separates the characters a message lists. */
    private const string LISTED_CHARACTER_SEPARATOR = " ";


    // Private fields.
    private readonly ErrorRepository _errorCreator;
    private readonly CompilerMessageCollection _messages;


    // Constructors.
    internal ProjectSettingsReader(ErrorRepository errorCreator, CompilerMessageCollection messages)
    {
        _errorCreator = errorCreator ?? throw new ArgumentNullException(nameof(errorCreator));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
    }


    // Internal methods.
    /* The project's settings, or null when one is missing or wrong, or the file could not be read, which has been
     * reported. The arguments are the values the command line gave, by setting; argumentNames, each setting's
     * argument's name, as messages name it. */
    internal ProjectSettings? Read(string projectDirectory,
        IReadOnlyDictionary<ProjectSetting, string> arguments,
        IReadOnlyDictionary<ProjectSetting, string> argumentNames)
    {
        ArgumentNullException.ThrowIfNull(projectDirectory, nameof(projectDirectory));
        ArgumentNullException.ThrowIfNull(arguments, nameof(arguments));
        ArgumentNullException.ThrowIfNull(argumentNames, nameof(argumentNames));

        string FilePath = Path.Combine(projectDirectory, ProjectFileSyntax.FILE_NAME);
        bool HasFile = File.Exists(FilePath);
        Dictionary<ProjectSetting, ProjectSettingValue> Values = new();
        HashSet<ProjectSetting> Given = new();
        int ErrorCount = _messages.ErrorCount;
        if (HasFile && !ReadFile(FilePath, Values, Given))
        {
            return null;
        }

        foreach ((ProjectSetting Setting, string Text) in arguments)
        {
            Given.Add(Setting);
            object? Value = ReadArgument(Setting, Text, argumentNames[Setting]);
            if (Value != null)
            {
                Values[Setting] = new(Value, null, CompilerMessageLocation.LINE_UNKNOWN, argumentNames[Setting]);
            }
        }
        /* A setting given a value of the wrong kind has been reported as such, and is not missing too. */
        foreach (ProjectSetting Setting in ProjectSetting.All.Where(
            setting => setting.IsMandatory && !Given.Contains(setting)))
        {
            _messages.AddError(HasFile
                ? _errorCreator.ProjectSettingMissing.CreateOptions(Setting.Key, ProjectFileSyntax.FILE_NAME,
                    argumentNames[Setting])
                : _errorCreator.ProjectSettingMissingWithoutFile.CreateOptions(Setting.Key,
                    ProjectFileSyntax.FILE_NAME, argumentNames[Setting]), CompilerMessageLocation.None, null);
        }

        string? Name = GetText(Values, ProjectSetting.Name, null);
        string? NameSpace = GetText(Values, ProjectSetting.NameSpace, null);
        string Version = GetText(Values, ProjectSetting.Version, ProjectFileSyntax.DEFAULT_VERSION)!;
        CheckName(Name, Values);
        CheckNameSpace(NameSpace, Values);
        CheckVersion(Version, Values);
        string? OutputDirectory = ReadOutputDirectory(projectDirectory, Values);
        int OptimizationLevel = ReadLevel(ProjectSetting.OptimizationLevel, Values);
        int SecurityLevel = ReadLevel(ProjectSetting.SecurityLevel, Values);
        int CommandLimit = ReadCommandLimit(Values);
        if (_messages.ErrorCount > ErrorCount)
        {
            return null;
        }

        Values.TryGetValue(ProjectSetting.MainClass, out ProjectSettingValue? MainClass);
        return new()
        {
            ProjectDirectory = projectDirectory,
            Name = Name!,
            Description = GetText(Values, ProjectSetting.Description, ProjectFileSyntax.DEFAULT_DESCRIPTION)!,
            Version = Version,
            NameSpace = NameSpace!,
            OutputDirectory = OutputDirectory!,
            MainClass = (string?)MainClass?.Value,
            MainClassSource = (MainClass == null) ? null : DescribeSource(MainClass),
            MainClassLocation = (MainClass == null) ? CompilerMessageLocation.None : GetLocation(MainClass),
            IsCheckedArithmetic = Values.TryGetValue(ProjectSetting.CheckedArithmetic,
                out ProjectSettingValue? Checked) && (bool)Checked.Value,
            OptimizationLevel = OptimizationLevel,
            SecurityLevel = SecurityLevel,
            CommandLimit = CommandLimit
        };
    }


    // Private static methods.
    /* The line of the file a position in it is on, counted from one. */
    private static int GetLine(ReadOnlySpan<byte> text, long position)
    {
        return text[..(int)position].Count((byte)'\n') + 1;
    }

    private static string? GetText(Dictionary<ProjectSetting, ProjectSettingValue> values, ProjectSetting setting,
        string? defaultValue)
    {
        return values.TryGetValue(setting, out ProjectSettingValue? Value) ? (string)Value.Value : defaultValue;
    }

    /* What gave a value, as messages name it: the project's file, or the argument of the command line. */
    private static string DescribeSource(ProjectSettingValue value)
    {
        return value.IsFromFile ? ProjectFileSyntax.FILE_NAME : value.ArgumentName!;
    }

    /* Where messages about a value are: at its line in the file, or with no place for the command line. */
    private static CompilerMessageLocation GetLocation(ProjectSettingValue value)
    {
        return value.IsFromFile ? new(value.FilePath, value.Line, CompilerMessageLocation.COLUMN_UNKNOWN)
            : CompilerMessageLocation.None;
    }

    /* A whole number of any size, written in digits after an optional sign, so that one too big for any level is
     * still known to be whole. */
    private static bool TryReadWholeNumber(string text, out BigInteger number)
    {
        return BigInteger.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
    }

    /* A path as a full one, a relative one taken from the base directory, or null when it is not a valid path. An
     * empty one is not, though Path.GetFullPath takes it as the base directory itself. */
    private static string? GetFullPath(string path, string baseDirectory)
    {
        if (path.Length == 0)
        {
            return null;
        }
        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path, baseDirectory));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /* Characters as a message lists them, apart. */
    private static string ListCharacters(string characters)
    {
        return string.Join(LISTED_CHARACTER_SEPARATOR, characters.ToCharArray());
    }

    /* Characters as a message names them in a sentence, each quoted, as in "'_', '-' and '.'". */
    private static string NameCharacters(string characters)
    {
        string[] Quoted = characters.Select(character => $"'{character}'").ToArray();
        return (Quoted.Length < 2) ? string.Concat(Quoted)
            : string.Join(", ", Quoted[..^1]) + " and " + Quoted[^1];
    }

    /* The text of the key or the string the reader is on, which is on that line of the file. Text which is not
     * valid UTF-8, or which escapes half of a character, is only found when it is read as text, and is a mistake in
     * the file as any other is, thrown as the JsonException the reader throws for the others. */
    private static string ReadText(ref Utf8JsonReader reader, int line)
    {
        try
        {
            return reader.GetString()!;
        }
        catch (InvalidOperationException e)
        {
            /* A JsonException counts lines from zero. */
            throw new JsonException(e.Message, null, line - 1, null, e);
        }
    }

    /* Why the reader rejected the file, without the place it appends to it, which the message's own place gives. */
    private static string GetReason(JsonException exception)
    {
        int PositionStart = exception.Message.LastIndexOf(JSON_POSITION_START, StringComparison.Ordinal);
        return (PositionStart == -1) ? exception.Message : exception.Message[..PositionStart];
    }


    // Private methods.
    /* The file's settings, each read as the kind its setting takes, and every setting the file gives, whatever its
     * value; false when the file could not be read or is no JSON object, which has been reported. A setting the
     * file names twice, one which is no setting, and a value of the wrong kind are reported, and the rest still
     * read. */
    private bool ReadFile(string filePath, Dictionary<ProjectSetting, ProjectSettingValue> values,
        HashSet<ProjectSetting> given)
    {
        byte[] Bytes;
        try
        {
            Bytes = File.ReadAllBytes(filePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _messages.AddError(_errorCreator.ProjectFileUnreadable.CreateOptions(e.Message),
                new CompilerMessageLocation(filePath), null);
            return false;
        }

        ReadOnlySpan<byte> Text = Bytes;
        if (Text.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            Text = Text[UTF8_BYTE_ORDER_MARK_LENGTH..];
        }

        Utf8JsonReader Reader = new(Text, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip });
        try
        {
            if (!Reader.Read() || (Reader.TokenType != JsonTokenType.StartObject))
            {
                _messages.AddError(_errorCreator.ProjectFileNotObject.CreateOptions(),
                    new CompilerMessageLocation(filePath), null);
                return false;
            }
            while (Reader.Read() && (Reader.TokenType == JsonTokenType.PropertyName))
            {
                int Line = GetLine(Text, Reader.TokenStartIndex);
                string Key = ReadText(ref Reader, Line);
                Reader.Read();
                ReadFileValue(ref Reader, Key, new(filePath, Line, CompilerMessageLocation.COLUMN_UNKNOWN),
                    values, given);
            }
            /* Reading past the object finds anything written after it, which the reader rejects. */
            Reader.Read();
        }
        catch (JsonException e)
        {
            int Line = (int)(e.LineNumber ?? 0) + 1;
            _messages.AddError(_errorCreator.ProjectFileInvalid.CreateOptions(GetReason(e)),
                new CompilerMessageLocation(filePath, Line, CompilerMessageLocation.COLUMN_UNKNOWN), null);
            return false;
        }
        return true;
    }

    /* The value of a key the file sets, the reader on it. */
    private void ReadFileValue(ref Utf8JsonReader reader,
        string key,
        CompilerMessageLocation location,
        Dictionary<ProjectSetting, ProjectSettingValue> values,
        HashSet<ProjectSetting> given)
    {
        ProjectSetting? Setting = ProjectSetting.All.FirstOrDefault(setting => setting.Key == key);
        if (Setting == null)
        {
            _messages.AddError(_errorCreator.ProjectSettingUnknown.CreateOptions(key, string.Join(", ",
                ProjectSetting.All.Select(setting => $"\"{setting.Key}\""))), location, null);
            reader.Skip();
            return;
        }
        if (!given.Add(Setting))
        {
            _messages.AddError(_errorCreator.ProjectSettingRepeated.CreateOptions(key), location, null);
            reader.Skip();
            return;
        }

        object? Value = (Setting.Kind, reader.TokenType) switch
        {
            (ProjectSettingKind.Text, JsonTokenType.String) => ReadText(ref reader, location.Line),
            (ProjectSettingKind.Boolean, JsonTokenType.True) => true,
            (ProjectSettingKind.Boolean, JsonTokenType.False) => false,
            (ProjectSettingKind.Integer, JsonTokenType.Number)
                when TryReadWholeNumber(Encoding.UTF8.GetString(reader.ValueSpan), out BigInteger Number) => Number,
            _ => null
        };
        if (Value == null)
        {
            _messages.AddError(GetWrongKindError(Setting, ProjectFileSyntax.FILE_NAME), location, null);
            reader.Skip();
            return;
        }
        values[Setting] = new(Value, location.FilePath, location.Line, null);
    }

    /* A value the command line gives, read as the kind its setting takes, or null when it is not one, which is
     * reported. */
    private object? ReadArgument(ProjectSetting setting, string text, string argumentName)
    {
        object? Value = setting.Kind switch
        {
            ProjectSettingKind.Text => text,
            ProjectSettingKind.Boolean when text == ProjectFileSyntax.VALUE_TRUE => true,
            ProjectSettingKind.Boolean when text == ProjectFileSyntax.VALUE_FALSE => false,
            ProjectSettingKind.Integer when TryReadWholeNumber(text, out BigInteger Number) => Number,
            _ => null
        };
        if (Value == null)
        {
            _messages.AddError(GetWrongKindError(setting, argumentName), CompilerMessageLocation.None, null);
        }
        return Value;
    }

    /* A value which is not of the kind its setting takes, given by the file or an argument. */
    private ErrorCreateOptions GetWrongKindError(ProjectSetting setting, string source)
    {
        return setting.Kind switch
        {
            ProjectSettingKind.Text => _errorCreator.ProjectSettingNotText.CreateOptions(setting.Key, source),
            ProjectSettingKind.Boolean => _errorCreator.ProjectSettingNotBoolean.CreateOptions(setting.Key, source),
            _ => _errorCreator.ProjectSettingNotInteger.CreateOptions(setting.Key, source)
        };
    }

    /* A project's name names the datapack's directory, so it has to be one on any system: some text, not "." or
     * "..", with no control character and none of the characters some system forbids. */
    private void CheckName(string? name, Dictionary<ProjectSetting, ProjectSettingValue> values)
    {
        if (name == null)
        {
            return;
        }
        bool IsValid = (name.Trim().Length > 0) && (name != CURRENT_DIRECTORY) && (name != PARENT_DIRECTORY)
            && !name.Any(character => char.IsControl(character) || PATH_FORBIDDEN_CHARACTERS.Contains(character));
        if (!IsValid)
        {
            Report(_errorCreator.ProjectNameInvalid.CreateOptions(name, DescribeSource(values[ProjectSetting.Name]),
                CURRENT_DIRECTORY, PARENT_DIRECTORY, ListCharacters(PATH_FORBIDDEN_CHARACTERS)),
                values[ProjectSetting.Name]);
        }
    }

    /* A namespace of the game is made of lowercase letters, digits, '_', '-' and '.'. */
    private void CheckNameSpace(string? nameSpace, Dictionary<ProjectSetting, ProjectSettingValue> values)
    {
        if (nameSpace == null)
        {
            return;
        }
        bool IsValid = (nameSpace.Length > 0) && nameSpace.All(character => char.IsAsciiLetterLower(character)
            || char.IsAsciiDigit(character) || ProjectFileSyntax.NAMESPACE_EXTRA_CHARACTERS.Contains(character));
        if (!IsValid)
        {
            ProjectSettingValue Value = values[ProjectSetting.NameSpace];
            Report(_errorCreator.ProjectNameSpaceInvalid.CreateOptions(nameSpace, DescribeSource(Value),
                NameCharacters(ProjectFileSyntax.NAMESPACE_EXTRA_CHARACTERS)), Value);
        }
    }

    /* A version is one to four whole numbers separated by '.', each part but the first optional. */
    private void CheckVersion(string version, Dictionary<ProjectSetting, ProjectSettingValue> values)
    {
        string[] Parts = version.Split(ProjectFileSyntax.VERSION_SEPARATOR);
        bool IsValid = (Parts.Length <= ProjectFileSyntax.VERSION_MAX_PARTS)
            && Parts.All(part => (part.Length > 0) && part.All(char.IsAsciiDigit));
        if (!IsValid)
        {
            ProjectSettingValue Value = values[ProjectSetting.Version];
            Report(_errorCreator.ProjectVersionInvalid.CreateOptions(version, DescribeSource(Value),
                ProjectFileSyntax.VERSION_MAX_PARTS, ProjectFileSyntax.VERSION_SEPARATOR), Value);
        }
    }

    /* The output directory as a full path: a relative one taken from the project's directory when the file gives
     * it, as it does by default, and from the working directory when the command line does. Null when it is not
     * a valid path, as an empty one is not, which is reported: the default, which is not given, only where the
     * project's directory itself is no full path. */
    private string? ReadOutputDirectory(string projectDirectory,
        Dictionary<ProjectSetting, ProjectSettingValue> values)
    {
        values.TryGetValue(ProjectSetting.OutputDirectory, out ProjectSettingValue? Value);
        string Written = (string?)Value?.Value ?? ProjectFileSyntax.DEFAULT_OUTPUT_DIRECTORY;
        string BaseDirectory = ((Value == null) || Value.IsFromFile) ? projectDirectory
            : Directory.GetCurrentDirectory();
        string? FullPath = GetFullPath(Written, BaseDirectory);
        if (FullPath != null)
        {
            return FullPath;
        }
        if (Value == null)
        {
            _messages.AddError(_errorCreator.ProjectDefaultOutputDirectoryInvalid.CreateOptions(Written,
                projectDirectory, ProjectSetting.OutputDirectory.Key), CompilerMessageLocation.None, null);
        }
        else
        {
            Report(_errorCreator.ProjectOutputDirectoryInvalid.CreateOptions(Written, DescribeSource(Value)),
                Value);
        }
        return null;
    }

    /* An optimization or security level, from 0 to 2, 1 when not given. A whole number out of that range, however
     * big, is reported as one. */
    private int ReadLevel(ProjectSetting setting, Dictionary<ProjectSetting, ProjectSettingValue> values)
    {
        if (!values.TryGetValue(setting, out ProjectSettingValue? Value))
        {
            return ProjectFileSyntax.DEFAULT_LEVEL;
        }

        BigInteger Level = (BigInteger)Value.Value;
        if ((Level < ProjectFileSyntax.MIN_LEVEL) || (Level > ProjectFileSyntax.MAX_LEVEL))
        {
            string Allowed = string.Join(", ", Enumerable.Range(ProjectFileSyntax.MIN_LEVEL,
                ProjectFileSyntax.MAX_LEVEL - ProjectFileSyntax.MIN_LEVEL + 1));
            Report(_errorCreator.ProjectLevelInvalid.CreateOptions(setting.Key, DescribeSource(Value), Level,
                Allowed), Value);
            return ProjectFileSyntax.DEFAULT_LEVEL;
        }
        return (int)Level;
    }

    /* The most commands one operation of the datapack may run, from 256, which the load operation's own commands
     * need, to the most the game rule holds, 33,554,432 when not given. A whole number out of that range, however
     * big, is reported as one. */
    private int ReadCommandLimit(Dictionary<ProjectSetting, ProjectSettingValue> values)
    {
        if (!values.TryGetValue(ProjectSetting.CommandLimit, out ProjectSettingValue? Value))
        {
            return ProjectFileSyntax.DEFAULT_COMMAND_LIMIT;
        }

        BigInteger Limit = (BigInteger)Value.Value;
        if ((Limit < ProjectFileSyntax.MIN_COMMAND_LIMIT) || (Limit > ProjectFileSyntax.MAX_COMMAND_LIMIT))
        {
            Report(_errorCreator.ProjectCommandLimitInvalid.CreateOptions(ProjectSetting.CommandLimit.Key,
                DescribeSource(Value), Limit, ProjectFileSyntax.MIN_COMMAND_LIMIT,
                ProjectFileSyntax.MAX_COMMAND_LIMIT), Value);
            return ProjectFileSyntax.DEFAULT_COMMAND_LIMIT;
        }
        return (int)Limit;
    }

    /* A mistake in a value, reported where it was given: at its line in the file, or with no place for the
     * command line. */
    private void Report(ErrorCreateOptions error, ProjectSettingValue value)
    {
        _messages.AddError(error, GetLocation(value), null);
    }
}
