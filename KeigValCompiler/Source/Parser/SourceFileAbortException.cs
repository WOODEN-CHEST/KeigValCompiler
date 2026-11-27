using KeigValCompiler.Error;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KeigValCompiler.Source.Parser;

/* Thrown when carrying on with a source file is pointless: it has produced so many errors that the rest would be
 * noise, or it is nested deeper than the parser reads. Error recovery points must not catch this - it is meant
 * to unwind all the way out of the file. */
internal class SourceFileAbortException : Exception
{
    // Fields.
    internal string? FilePath { get; private init; }
    /* Why the file was given up on, when that is a message of its own rather than the errors already queued. */
    internal CompilerMessage? Reason { get; private init; }


    // Constructors.
    internal SourceFileAbortException(string? filePath)
        : base($"Stopped reading the file \"{filePath}\" after {CompilerMessageCollection.MAX_ERRORS_PER_FILE} "
            + "errors. Any remaining errors in it were not looked for.")
    {
        FilePath = filePath;
    }

    internal SourceFileAbortException(CompilerMessage reason)
        : base(reason?.ToString() ?? throw new ArgumentNullException(nameof(reason)))
    {
        FilePath = reason.Location.FilePath;
        Reason = reason;
    }
}