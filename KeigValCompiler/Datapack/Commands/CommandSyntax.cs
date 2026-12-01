namespace KeigValCompiler.Datapack.Commands;

/* The words of the commands the compiler writes, as Java 26.3's command grammar reads them. As KGVL.cs does for
 * KGVL's own syntax, this holds every one of them, so that none is written where it is used. */
internal static class CommandSyntax
{
    // Static fields.
    internal const string TELLRAW = "tellraw";
    internal const string TITLE = "title";
    internal const string TITLE_ACTION_BAR = "actionbar";

    /* Every player online. */
    internal const string SELECTOR_ALL_PLAYERS = "@a";

    internal const char ARGUMENT_SEPARATOR = ' ';
}
