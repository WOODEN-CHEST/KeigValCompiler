namespace KeigValCompiler.Semantician.Library;

/* What a builtin member does, which is what the backend will switch on to emit it. One operation
 * serves every type it applies to, and the bound signature says which: Add is the same entry for
 * all integer widths and for decimal, and Convert for every conversion, its source and target
 * taken from the signature. */
internal enum IntrinsicOperation
{
    /* Arithmetic. */
    Add,
    Subtract,
    Multiply,
    Divide,
    Remainder,
    Plus,
    Negate,
    Increment,
    Decrement,

    /* Logic and bits. */
    Not,
    And,
    Or,
    Xor,
    Complement,
    ShiftLeft,
    ShiftRight,
    ShiftRightUnsigned,

    /* Comparison. */
    Equal,
    NotEqual,
    LessThan,
    GreaterThan,
    LessThanOrEqual,
    GreaterThanOrEqual,
    Compare,

    /* Conversion and text. */
    Convert,
    Parse,
    TryParse,
    ToText,

    /* What every object can do. */
    SameReference,
    ObjectEquals,
    HashCode,

    /* Decimal rounding. */
    Floor,
    Ceiling,
    Truncate,
    Round,
    RoundToDecimals,

    /* Decimal's square root and the functions which approximate. */
    Sqrt,
    Cbrt,
    RootN,
    Pow,
    Exp,
    Exp10,
    Log,
    LogBase,
    Log2,
    Log10,
    Sin,
    Cos,
    Tan,
    Asin,
    Acos,
    Atan,
    Atan2,
    Sinh,
    Cosh,
    Tanh,

    /* Strings and arrays. */
    NewRepeatedString,
    NewStringFromChars,
    Length,
    GetElement,
    SetElement,
    Concat,
    Substring,
    IndexOf,

    /* Nullable values. */
    NewNullable,
    HasValue,
    GetValue,

    /* Text components and their builders: making an empty one, one of plain text, or of another kind, from a
     * string, or by joining two; changing a style, or the fallback text, which a component's With functions do on a
     * copy and a builder's Set functions on itself; appending a part; and turning one into the other. */
    TextCreateEmpty,
    TextCreate,
    TextCreateTranslatable,
    TextCreateKeybind,
    TextFromString,
    TextJoin,
    TextSetColor,
    TextSetBold,
    TextSetItalic,
    TextSetUnderlined,
    TextSetStrikethrough,
    TextSetObfuscated,
    TextSetInsertion,
    TextSetFallback,
    TextAppend,
    TextToBuilder,
    TextBuild,

    /* Text colours: one of the game's named ones, one of given amounts, and each amount. */
    ColorNamed,
    ColorCreate,
    ColorRed,
    ColorGreen,
    ColorBlue,

    /* The server, and what audiences do. */
    ServerInstance,
    SendMessage,
    SendActionBar
}
