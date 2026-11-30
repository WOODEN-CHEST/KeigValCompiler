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


## Smaller integer types.

`byte`, `ubyte`, `short`, `ushort` and `char` are stored like `int`, in a score as their value or in NBT, but in a byte
tag (`byte`, `ubyte`) or a short tag (`short`, `ushort`, `char`). KGVL's `byte` is signed, and `ubyte` unsigned. An
unsigned value too big for the signed tag is stored as its bit pattern, so `(ubyte)200` is the byte tag `-56b`, and
reading it back takes `floor_mod(x, 256)`.

As in C#, arithmetic on them is done in `int`: `byte + byte` is an `int`. Their values always lie within their type's
range, so range analysis knows that `+`, `-` and nearly every `*` between two of them cannot overflow an `int`. The one
exception is a product of two unsigned 16-bit values (`ushort`, `char`), which can reach 4,294,836,225.

Only converting back to the smaller type is their own. That covers a cast, a compound assignment (`b += 1` is
`b = (byte)(b + 1)`), `++` and `--`:
* In unchecked code it wraps around. For an unsigned type of n bits that is `floor_mod(x, 2^n)`, and for a signed one
  `add[floor_mod(add[floor_mod(x, 2^n), 2^(n-1)], 2^n), -2^(n-1)]`, which no input makes fail. Storing into an NBT
  byte or short tag wraps by itself.
* In checked code, a value outside the type's range throws `OverflowException`. For a `byte`,
  `conditional(int_value_check(value: x, test: {min: -128, max: 127}), x, div(1, 0))` fails exactly then.
* `b++` on a `byte` in a score is `scoreboard players add <b> 1` in unchecked code, followed by
  `execute if score <b> matches 128 run scoreboard players set <b> -128`. In checked code, a range test comes before
  the add instead, as for `int`.


## Unsigned 32-bit integers.

A `uint` is stored as the bit pattern of its value, the way an `int` holds it: values from 2^31 up are stored as the
value minus 2^32. Range analysis tracks the unsigned value, and the stored value's range follows from it.

These compile to the same commands as for `int`, speculation included, since only the bits matter to them:
* `+`, `-` and `*` in unchecked code, `<<`, and the bitwise operators;
* `==` and `!=`;
* casts between `int` and `uint`, and from a smaller type to `uint`, in unchecked code, which need nothing;
* conversions from `uint` to a smaller type in unchecked code, which keep the low bits.

A node of these still fails when its result, worked out from the stored values, does not fit an `int`, as when `a + b`
crosses from 2^31 - 1 to 2^31 although the `uint` does not overflow. Speculation then takes the slow path, which gives
the right result, and range analysis proves an expression only when none of its nodes can fail this way.

The rest work on the value with its top bit flipped,
`flip(x) = conditional(x >= 0, add[x, MinValue], add[x, MaxValue, 1])`, which never fails. That is the unsigned value
minus 2^31, so it orders like the unsigned value:
* `<`, `<=`, `>` and `>=` compare flipped values. For example, `a <= b` is
  `int_value_check(value: flip(a), test: {max: flip(b)})`, and nothing in that predicate can fail.
* Checked `+` is `flip(add[flip(a), flip(b), MaxValue, 1])`, and checked `-` is
  `flip(add[flip(a), sub(-1, flip(b)), 1, MinValue])`. The inner `add` is the result minus 2^31, so its own range check
  is the unsigned overflow check.
* Checked `*`: a product with an operand of 2^31 or more fits only when the other is 0 or 1. Otherwise both are below
  2^31, and with `m = mul[a, div(b, 2)]`, `flip(add[m, m, mul[a, mod(b, 2)], MinValue])` sums the exact product minus
  2^31, failing exactly when the product does not fit.
* `/` and `%` of `a` by `b` are built so that every node fits in an `int`, and only a zero divisor fails:
  * When `b` is 2^31 or more, the quotient is 1 and the remainder `sub(a, b)` if `a >= b`, and otherwise 0 and `a`.
  * Otherwise, when `a` is below 2^31, they are `div` and `mod`, as for `int`.
  * Otherwise `a` is halved first, into `h = add[floor_div(a, 2), MaxValue, 1]` and `bit = floor_mod(a, 2)`. With
    `q = div(h, b)` and `r = mod(h, b)`, the quotient is `2 * q + c` and the remainder `2 * r + bit - c * b`, where
    `c` is 1 when `2 * r + bit >= b`, and 0 otherwise. The test is done as `r >= n - floor_div(n, 2)`, with
    `n = sub(b, bit)`, since `2 * r + bit` may not fit. A quotient of 2^31 or more is stored as itself minus 2^32.
* `>>` shifts in zeros. Shifting by k, from 1 to 31, is `floor_div(x, 2^k)`, plus 2^(32-k) when the stored value is
  negative, which for k = 1 is written `add[floor_div(x, 2), MaxValue, 1]`.
* Checked conversions test the stored value. Those to `uint` from a signed type, and from `uint` to `int`, throw when
  it is below 0. Those from `uint` to a smaller type throw when it is below 0 or above the type's `MaxValue`.
* Checked `++` throws only at the stored value -1, which is `uint.MaxValue`, and checked `--` only at 0, so their range
  tests cost the same as for `int`.
* Unary `-` converts a `uint` to `long` first, as in C#. Conversions between `uint` and `long` or `decimal`, `ToString`
  and `Parse` translate between the stored value and the unsigned value it stands for. Their details belong with those
  types.
