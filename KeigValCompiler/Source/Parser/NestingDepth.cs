using KeigValCompiler.Error;

namespace KeigValCompiler.Source.Parser;

/* How deeply what the parser is reading in one file is nested, which is limited. Every type, member, statement
 * and value written inside another is one level deeper than it, and so is each link of a chain, such as each
 * ".Next" of "a.Next.Next" or each "+ x" of "a + x + x", which the parser reads in a loop but which nest in what
 * it builds. The stages after the parser walk what it built by recursion, as the parser itself reads it, so each
 * level costs stack in each of them; a file nested deeper than MAX_DEPTH is given up on with one error, rather
 * than any stage running out of stack on it (decided with the owner on 2026-11-27). */
internal sealed class NestingDepth
{
    // Internal static fields.
    internal const int MAX_DEPTH = 512;


    // Private fields.
    private readonly SourceDataParser _parser;
    private readonly ErrorRepository _errorRepository;
    private int _depth = 0;


    // Constructors.
    internal NestingDepth(SourceDataParser parser, ErrorRepository errorRepository)
    {
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _errorRepository = errorRepository ?? throw new ArgumentNullException(nameof(errorRepository));
    }


    // Internal methods.
    /* One level deeper, until the level returned is disposed. */
    internal NestingLevel Enter()
    {
        NestingLevel Level = Mark();
        Deepen();
        return Level;
    }

    /* The depth to come back to when the level returned is disposed, for a chain whose links each go one level
     * deeper through Deepen. */
    internal NestingLevel Mark()
    {
        return new(this, _depth);
    }

    /* One level deeper, until the level last marked or entered is disposed. Past the limit, the file is given up
     * on where the parser stands. */
    internal void Deepen()
    {
        _depth++;
        if (_depth > MAX_DEPTH)
        {
            CompilerMessageLocation Location = new(_parser.FilePath, _parser.Line,
                _parser.GetColumn(_parser.DataIndex));
            throw new SourceFileAbortException(new CompilerMessage(
                _errorRepository.NestedTooDeep.CreateOptions(MAX_DEPTH), Location, null));
        }
    }

    /* Back to a depth marked earlier, as a NestingLevel does when disposed. */
    internal void Restore(int depth)
    {
        _depth = depth;
    }
}
