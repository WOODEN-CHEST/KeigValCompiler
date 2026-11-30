# Integers.

Detailed explanation on how integers are handled in the language and datapacks.


## Overflow.

Integer arithmetic overflows as in C#. Code is either unchecked or checked:

* In unchecked code, a result that does not fit its type wraps around: it keeps the low bits of the exact result, so
  `int.MaxValue + 1` is `int.MinValue`.
* In checked code, such a result throws `OverflowException` instead.

Code is unchecked by default, and checked when it is written inside a `checked` expression or statement,
`checked(a * b)` or `checked { ... }`. Inside checked code, `unchecked(...)` and `unchecked { ... }` make code
unchecked again. A project can make checked the default with the `checked_arithmetic` option of its
[config file](/spec/kglv-project-json.md). As in C#, the context covers only the operators written inside it, not the
bodies of the functions called from there.

The context decides what an overflow does for `+`, `-`, `*`, unary `-`, `++`, `--`, their compound assignments, and
explicit conversions from one integer type to another. It also decides `MinValue / -1` and `MinValue % -1` of a signed
type: in unchecked code they give `MinValue` and 0, and in checked code both throw `OverflowException`. Dividing by zero
throws `DivideByZeroException` in both. Shifts and bitwise operators never overflow.

Constants are worked out when compiling. As in C#, a constant that overflows is an error, unless it is written inside
`unchecked`, where it wraps around.


## What the game provides.

Integer math is built from scoreboard operations and from number providers, which the `compute` command runs. In
Minecraft 26.3 they behave as follows. Below, `add[a, b]` stands for a provider node with a list of inputs, and
`sub(a, b)` for one with a left and a right input.

Scoreboard operations work on 32-bit ints:
* `+=`, `-=`, `*=`, `scoreboard players add` and `scoreboard players remove` wrap around, as unchecked code does.
* `/=` and `%=` are floor division and floor modulo, which differ from C#'s for negative operands, and they give an
  error when dividing by zero.

Number providers:
* Every node's result must fit in an int, or the command fails.
* Inside one `add`, `mul` or `avg` node the running total is a 64-bit long, so a partial sum may leave int's range as
  long as the node's result comes back into it: `add[MaxValue, 1, -1]` is `MaxValue`. A `mul` total past 64 bits wraps
  around silently.
* `div` and `mod` round towards zero, as C# does. `MinValue / -1` gives `MinValue` and `MinValue % -1` gives 0. A zero
  divisor fails.
* `sub` fails when its result does not fit, and `negate` and `abs` fail for `MinValue`.
* Only the branch a `conditional` takes is evaluated, so a node such as `div(1, 0)` in a branch makes the tree fail
  exactly when that branch is taken.

When a `compute` command fails:
* the function it is in goes on with its next command, and nothing is logged;
* `execute store result` stores 0 into its target, overwriting what was there;
* `execute store success` stores 0, and 1 for a `compute` that succeeds, even when its result is 0.

Two places turn a failure into 0 without the command failing: a value or bound of a predicate, such as
`int_value_check`, and `data modify ... compute`.

Storing with `execute store result storage ... byte` or `short` keeps the low 8 or 16 bits, so it wraps around. The
`storage` provider reads an NBT long as its low 32 bits.


## Costs.

What a command line adds to a tick on a Paper 26.3 server, measured in steady state with `tick sprint`. Runs vary by
10 to 25%, and from day to day by more, so the ratios matter more than the numbers.

| Command line | µs |
|---|---|
| `scoreboard players add <x> 5` | 0.18 |
| `scoreboard players operation <x> += <y>` | 0.23, about 0.3 in a chain of mixed operations |
| `execute if score <x> matches 0 run function ...`, when it does not call | 0.17 |
| `execute store result score <r> run compute ...`, adding two scores | 0.55 |
| the same, with `store success score <ok>` added | 0.8 |
| the same, when the `compute` fails by an overflow | 3.9 |
| the same, when the `compute` fails by a zero divisor | 2.0 |
| a `compute` adding two NBT values instead of two scores | 0.8 |
| `execute store result storage ... int 1 run compute ...`, adding two scores | 0.8 |
| `execute store result score <r> run data get storage ...` | 0.46 |
| an empty function call | 0.16 |

Inside a tree, each further score read costs about 0.08 µs, and each further node of another kind about 0.015 µs.

For `r = a * b + c * d - e`, six scoreboard operations take 1.83 µs, and one `compute` 0.85 µs, or about 1.0 µs with
the test for failure described below.


## Signed 32-bit integers.

Signed 32-bit integers are the simplest. They are represented as either scoreboards, or NBT integers.

Math with them is done with either scoreboard operations, or number providers. A `compute` costs about as much as two
or three scoreboard operations, while each further operator in it costs only a small part of one. So one operation done
in place, such as `x += y`, is cheaper as a scoreboard operation, one or two operators come out about even, and
anything longer is cheaper as a `compute`. Number providers read NBT values as easily as scores, while scoreboard
operations need their operands in scores, and copying a value from NBT into a score costs about two scoreboard
operations.


### Range analysis.

The compiler tracks, for every integer value, a range it is known to lie in. Ranges come from the type, from constants,
from operations (`x % 10` lies in -9 to 9), from the conditions guarding the code (`if (x < 1000)`), and from loop
bounds. An operation whose result's range fits its type cannot overflow, and a division whose divisor's range leaves
out 0 cannot throw. An expression none of whose operations can fail is **proven**, and needs no check of any kind.


### Compiling an expression.

Each arithmetic expression is compiled in one of the ways below. Where more than one is correct, the compiler takes
the cheapest by the costs above.

**Proven.** A plain `compute`, or scoreboard operations. Nothing can fail, so nothing is checked.

**Unchecked.** For `+`, `-` and `*`, the wrapped result is the exact result modulo 2^32. So when every node of a tree
fits in an int, the tree's exact result is already the wrapped one, and when a node does not fit, the command fails.
Unchecked code is therefore compiled speculatively: the tree runs first, and only when it failed does a slow path
compute the result again with scoreboard operations, which wrap by themselves.

A failure is noticed by its result. A failing `compute` stores 0, so the result goes into a score, and a 0 sends the
code to the slow path, which gives the right result either way. A real 0 then takes the slow path too, at the cost of a
function call and the scoreboard operations, though without a failure. Where 0 is a common result, the success is
stored and tested instead, which costs about 0.2 µs more on every run but never takes the slow path needlessly.

For example, `r = a * b + c`, unchecked and not proven:

```mcfunction
execute store result score <r> run compute default integer {type:add,inputs:[{type:mul,inputs:[<a>,<b>]},<c>]}
execute if score <r> matches 0 run function <slow path>
```

where the slow path is:

```mcfunction
scoreboard players operation <r> = <a>
scoreboard players operation <r> *= <b>
scoreboard players operation <r> += <c>
```

Nodes may be merged in unchecked code, as in `add[a, b, sub(-1, c), 1, d]` for `a + b - c + d` (`sub(-1, c)` is
`-c - 1`, which never overflows), since a merged node fails only when its exact result does not fit. A `mul` whose
64-bit total wrapped around still gives the right result whenever it succeeds, because its result stays equal to the
exact one modulo 2^32.

A failure and its slow path cost about 6 µs, eight times a run that does not fail, so speculating pays only while
overflow is rare, as it is in most code.

**Explicitly unchecked.** Code written inside `unchecked` is expected to wrap around, as hashes and random number
generators do. Unless it is proven, it is compiled straight to scoreboard operations, without speculating.

**Short unchecked code.** One operation done in place, such as `x += y`, `i++` or `h *= 31`, and code of one or two
operators where the costs favour it, compile to scoreboard operations. They wrap by themselves, so they need no check.
A constant operand needs a score holding it, except in `scoreboard players add` and `remove`.

**Checked.** One `compute`, its failure noticed in the same way. Its tree has one node per operator, as written:
`a + b + c` is `add[add[a, b], c]`, because C# throws when `a + b` overflows even if adding `c` would bring it back,
and a `mul` of two ints never wraps its 64-bit total. When the test sends it there, the failure path evaluates the
expression again one operator at a time, in C#'s order, and throws the exception of the first operator that fails. If
none fails, the 0 was the real result.


### Rules for compute commands.

1. A `compute` whose tree can fail has its failure noticed, by testing its result for 0 or by storing its success,
   unless it is proven.
2. A node that can fail is never put in a predicate or in `data modify ... compute`, where its failure would silently
   become 0. It is computed first, by a `compute` of its own.
3. A failing `compute` overwrites its store target with 0. Where the slow path still reads the target's old value, as
   in `x = x * y + z`, or code after a caught exception can see it, the result goes into a temporary score first.
4. Speculated code only reads scores and NBT and computes, with no function calls or other effects, so that the slow
   path can compute it again from the same inputs.


### Increments and compound assignment.

`x++`, `x--` and `x += c` with a constant `c` are `scoreboard players add` and `remove` in unchecked code. In checked
code a range test comes first, which doubles the cost to about 0.36 µs:

```mcfunction
execute if score <x> matches 2147483643.. run <throw OverflowException>
scoreboard players add <x> 5
```


### Division and remainder.

Scoreboard division rounds down, while programming languages typically round towards 0. To round towards 0, division
and remainder use the `div` and `mod` providers, since those do round towards 0. Scoreboard `/=` and `%=` are used only
where the dividend is known to be at least 0 and the divisor above 0, since rounding down and rounding towards 0 agree
there.

A zero divisor makes the `compute` fail, so it is noticed like any other failure, and only the slow or failure path
tests the divisor and throws `DivideByZeroException`. A slow path still divides with `div` and `mod`, on operands it has
already worked out into scores.

In unchecked code, `div` and `mod` already give what `MinValue / -1` and `MinValue % -1` are defined as. In checked
code, where both throw, a divisor that may be -1 is guarded so that the tree fails for `MinValue`:
`conditional(divisor == -1, negate(dividend), div(dividend, divisor))` for `/`, and
`conditional(divisor == -1, mul[negate(dividend), 0], mod(dividend, divisor))` for `%`.
