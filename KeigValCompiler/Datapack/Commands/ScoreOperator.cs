namespace KeigValCompiler.Datapack.Commands;

/* The operators of "scoreboard players operation", each setting the target's score from its own and the
 * source's: "=", "+=", "-=" and "*=", which wrap around, "/=" and "%=", floor division and floor modulo, which fail
 * for a source of 0, "<" and ">", the smaller and the larger of the two, and "><", which swaps them. */
internal enum ScoreOperator
{
    Assign,
    Add,
    Subtract,
    Multiply,
    FloorDivide,
    FloorModulo,
    Min,
    Max,
    Swap
}
