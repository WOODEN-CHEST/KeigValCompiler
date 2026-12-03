namespace KeigValCompiler.Datapack.Commands;

/* What "execute store" puts into its target: the result of what follows, or whether it succeeded, as 1 or 0. */
internal enum StoreKind
{
    Result,
    Success
}
