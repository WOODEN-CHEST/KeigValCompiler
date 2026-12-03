namespace KeigValCompiler.Generation;

/* The ways the paths through code of the intermediate form can end, each a flag: by reaching the code's end, which
 * the code after it then follows, by returning from the function, and by ending the round of the innermost loop
 * around the code, with "break" or with "continue". */
[Flags]
internal enum PathEnds
{
    None = 0,
    End = 1,
    Return = 2,
    Break = 4,
    Continue = 8
}
