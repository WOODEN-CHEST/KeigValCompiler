using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Pack;

namespace KeigValCompiler.Datapack.Commands;

/* A command of a datapack's function, as a model rather than text, so that the model can be changed before the
 * datapack is written. Each kind of command writes itself as one line of a function's file, as Java 26.3's command
 * grammar reads it, naming what it refers to through the resolver. */
internal abstract class DatapackCommand
{
    // Internal static methods.
    /* How a command refers to a register's score: its score holder, then its objective. */
    internal static string WriteScore(Register register, IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(register, nameof(register));
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        return names.GetScoreHolder(register) + CommandSyntax.ARGUMENT_SEPARATOR + names.GetObjective(register);
    }


    // Internal methods.
    internal abstract string Write(IDatapackNameResolver names);

    /* The most the command can cost of the command quota when it runs, as Java 26.3 counts it: 1, unless a kind of
     * command says otherwise, each test in it counted as passing. A call costs what callCost gives for the function
     * it calls, the call and what the function runs. Null when what it costs cannot be known when compiling, as for
     * a macro line whose arguments can make any command, which is only known when it runs, or a call of a function
     * whose cost cannot. */
    internal virtual long? GetMostCost(Func<DatapackFunction, long?> callCost)
    {
        ArgumentNullException.ThrowIfNull(callCost, nameof(callCost));
        return 1;
    }


    // Protected static methods.
    /* Refuses text which a command holds as it is, such as a message, when the game would not read it back as
     * written in a function's file: text holding a line break, at which the game splits the file, or, at the end
     * of the line, text ending in what the game trims from a line, a space or a control character, or in the
     * '\' which joins the next line to it. */
    protected static void CheckLineText(string text, bool isAtLineEnd, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(text, parameterName);
        if (text.IndexOfAny(CommandSyntax.LINE_BREAKS.ToCharArray()) >= 0)
        {
            throw new ArgumentException($"\"{text}\" holds a line break, at which the game splits a function's "
                + "file.", parameterName);
        }
        if (isAtLineEnd && (text.Length != 0) && ((text[^1] <= CommandSyntax.LAST_TRIMMED)
            || (text[^1] == CommandSyntax.LINE_CONTINUATION)))
        {
            throw new ArgumentException($"\"{text}\" ends a line in what the game trims from it, or in what joins "
                + "the next line to it.", parameterName);
        }
    }
}
