namespace KeigValCompiler.Datapack.Commands;

/* How "data modify" changes a place of the main storage: setting the tag there, or appending to the list
 * there. */
internal enum DataModification
{
    Set,
    Append
}
