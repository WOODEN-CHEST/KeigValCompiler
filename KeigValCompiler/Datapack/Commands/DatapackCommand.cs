namespace KeigValCompiler.Datapack.Commands;

/* A command of a datapack's function, as a model rather than text, so that the model can be changed before the
 * datapack is written. Each kind of command writes itself as one line of a function's file, as Java 26.3's command
 * grammar reads it, naming what it refers to through the resolver. */
internal abstract class DatapackCommand
{
    // Internal methods.
    internal abstract string Write(IDatapackNameResolver names);
}
