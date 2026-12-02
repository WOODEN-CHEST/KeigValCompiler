using KeigValCompiler.Semantician.Member;

namespace KeigValCompiler.Semantician.Library.Bindings;

/* KGVL.Text: TextComponent, TextComponentBuilder and TextColor, every member of which the compiler implements, since
 * each touches how a component or a colour is stored. A component's With functions and a builder's Set functions
 * share their operations, which change one thing of a copy or of the builder itself, as the type says. */
internal class TextBindings : ILibraryBindingProvider
{
    // Static fields.
    private const string NAME_EMPTY = "Empty";
    private const string NAME_CREATE_EMPTY = "CreateEmpty";
    private const string NAME_CREATE = "Create";
    private const string NAME_CREATE_TRANSLATABLE = "CreateTranslatable";
    private const string NAME_CREATE_KEYBIND = "CreateKeybind";
    private const string NAME_CREATE_BUILDER = "CreateBuilder";
    private const string NAME_TO_BUILDER = "ToBuilder";
    private const string NAME_APPEND = "Append";
    private const string NAME_BUILD = "Build";
    private const string PREFIX_WITH = "With";
    private const string PREFIX_SET = "Set";
    private const string NAME_RED_AMOUNT = "RedAmount";
    private const string NAME_GREEN_AMOUNT = "GreenAmount";
    private const string NAME_BLUE_AMOUNT = "BlueAmount";

    /* What a component's With functions and a builder's Set functions change, after their prefix, with the type
     * they take. */
    private static readonly (string Name, IntrinsicOperation Operation)[] _styleChanges = new[]
    {
        ("Color", IntrinsicOperation.TextSetColor), ("Bold", IntrinsicOperation.TextSetBold),
        ("Italic", IntrinsicOperation.TextSetItalic), ("Underlined", IntrinsicOperation.TextSetUnderlined),
        ("Strikethrough", IntrinsicOperation.TextSetStrikethrough),
        ("Obfuscated", IntrinsicOperation.TextSetObfuscated), ("Insertion", IntrinsicOperation.TextSetInsertion),
        ("Fallback", IntrinsicOperation.TextSetFallback)
    };

    /* TextColor's static properties for the game's 16 named colours, by name, with the colour each is, as 0xRRGGBB,
     * the game's own for that name. */
    private static readonly (string Name, int Rgb)[] _namedColors = new[]
    {
        ("Black", 0x000000), ("DarkBlue", 0x0000AA), ("DarkGreen", 0x00AA00), ("DarkAqua", 0x00AAAA),
        ("DarkRed", 0xAA0000), ("DarkPurple", 0xAA00AA), ("Gold", 0xFFAA00), ("Gray", 0xAAAAAA),
        ("DarkGray", 0x555555), ("Blue", 0x5555FF), ("Green", 0x55FF55), ("Aqua", 0x55FFFF), ("Red", 0xFF5555),
        ("LightPurple", 0xFF55FF), ("Yellow", 0xFFFF55), ("White", 0xFFFFFF)
    };


    // Internal static methods.
    /* The colour, as 0xRRGGBB, of TextColor's static property of this name, one of the game's named colours, or
     * null when no such property is bound. */
    internal static int? GetNamedColor(string propertyName)
    {
        ArgumentNullException.ThrowIfNull(propertyName, nameof(propertyName));
        return _namedColors.Where(color => color.Name == propertyName).Select(color => (int?)color.Rgb)
            .FirstOrDefault();
    }


    // Private static methods.
    private static void AddColorBindings(LibraryBindingTable table)
    {
        SignatureBuilder Color = new(LibraryTypes.TextColor);
        foreach (string Name in _namedColors.Select(color => color.Name))
        {
            table.AddIntrinsic(Color.StaticPropertyGetter(Name, Color.Self), IntrinsicOperation.ColorNamed);
        }
        table.AddIntrinsic(Color.PropertyGetter(NAME_RED_AMOUNT, LibraryTypes.Int32), IntrinsicOperation.ColorRed);
        table.AddIntrinsic(Color.PropertyGetter(NAME_GREEN_AMOUNT, LibraryTypes.Int32),
            IntrinsicOperation.ColorGreen);
        table.AddIntrinsic(Color.PropertyGetter(NAME_BLUE_AMOUNT, LibraryTypes.Int32), IntrinsicOperation.ColorBlue);
        table.AddIntrinsic(Color.StaticMethod(NAME_CREATE, Color.Self, LibraryTypes.Int32, LibraryTypes.Int32,
            LibraryTypes.Int32), IntrinsicOperation.ColorCreate);
    }

    private static void AddComponentBindings(LibraryBindingTable table)
    {
        SignatureBuilder Component = new(LibraryTypes.TextComponent);
        SignatureType Builder = SignatureType.Of(LibraryTypes.TextComponentBuilder);
        table.AddIntrinsic(Component.StaticPropertyGetter(NAME_EMPTY, Component.Self),
            IntrinsicOperation.TextCreateEmpty);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE_EMPTY, Component.Self),
            IntrinsicOperation.TextCreateEmpty);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE, Component.Self, LibraryTypes.String),
            IntrinsicOperation.TextCreate);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE, Component.Self, LibraryTypes.String,
            LibraryTypes.TextColor), IntrinsicOperation.TextCreate);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE_TRANSLATABLE, Component.Self, LibraryTypes.String,
            new SignatureParameter(SignatureType.ArrayOf(Component.Self), FunctionParameterModifier.Params)),
            IntrinsicOperation.TextCreateTranslatable);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE_KEYBIND, Component.Self, LibraryTypes.String),
            IntrinsicOperation.TextCreateKeybind);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE_BUILDER, Builder), IntrinsicOperation.TextCreateEmpty);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE_BUILDER, Builder, LibraryTypes.String),
            IntrinsicOperation.TextCreate);
        table.AddIntrinsic(Component.StaticMethod(NAME_CREATE_BUILDER, Builder, LibraryTypes.String,
            LibraryTypes.TextColor), IntrinsicOperation.TextCreate);
        AddStyleChanges(table, Component, PREFIX_WITH);
        table.AddIntrinsic(Component.Method(NAME_TO_BUILDER, Builder), IntrinsicOperation.TextToBuilder);
        table.AddIntrinsic(Component.BinaryOperator(OverloadableOperator.Addition), IntrinsicOperation.TextJoin);
        table.AddIntrinsic(Component.Conversion(true, LibraryTypes.String, Component.Self),
            IntrinsicOperation.TextFromString);
    }

    private static void AddBuilderBindings(LibraryBindingTable table)
    {
        SignatureBuilder Builder = new(LibraryTypes.TextComponentBuilder);
        SignatureType Component = SignatureType.Of(LibraryTypes.TextComponent);
        table.AddIntrinsic(Builder.StaticMethod(NAME_CREATE, Builder.Self), IntrinsicOperation.TextCreateEmpty);
        table.AddIntrinsic(Builder.StaticMethod(NAME_CREATE, Builder.Self, LibraryTypes.String),
            IntrinsicOperation.TextCreate);
        table.AddIntrinsic(Builder.StaticMethod(NAME_CREATE, Builder.Self, LibraryTypes.String,
            LibraryTypes.TextColor), IntrinsicOperation.TextCreate);
        AddStyleChanges(table, Builder, PREFIX_SET);
        table.AddIntrinsic(Builder.Method(NAME_APPEND, Builder.Self, Component), IntrinsicOperation.TextAppend);
        table.AddIntrinsic(Builder.Method(NAME_BUILD, Component), IntrinsicOperation.TextBuild);
    }

    /* The functions changing one thing of a component or a builder, each returning the type it is on and taking
     * what it changes, which may be null: a colour, a decoration, or a text. */
    private static void AddStyleChanges(LibraryBindingTable table, SignatureBuilder member, string prefix)
    {
        foreach ((string Name, IntrinsicOperation Operation) in _styleChanges)
        {
            SignatureType Taken = Operation switch
            {
                IntrinsicOperation.TextSetColor => SignatureType.NullableOf(SignatureType.Of(LibraryTypes.TextColor)),
                IntrinsicOperation.TextSetInsertion or IntrinsicOperation.TextSetFallback
                    => SignatureType.Of(LibraryTypes.String),
                _ => SignatureType.NullableOf(SignatureType.Of(LibraryTypes.Boolean))
            };
            table.AddIntrinsic(member.Method(prefix + Name, member.Self, Taken), Operation);
        }
    }


    // Inherited methods.
    public void AddBindings(LibraryBindingTable table)
    {
        ArgumentNullException.ThrowIfNull(table, nameof(table));

        AddColorBindings(table);
        AddComponentBindings(table);
        AddBuilderBindings(table);
    }
}
