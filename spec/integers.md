# Integers.

Detailed explanation on how integers are handled in the language and datapacks.


## Overflow.

Integer arithmetic overflows as in C#. Code is either unchecked or checked:

* In unchecked code, a result that does not fit its type wraps around: it keeps the low bits of the exact result, so
  `int.MaxValue + 1` is `int.MinValue`.
* In checked code, such a result throws `OverflowException` instead.

Code is unchecked by default, and checked when it is written inside a `checked` expression or statement,
`checked(a * b)` or `checked { ... }`. Inside checked code, `unchecked(...)` and `unchecked { ... }` make code
unchecked again. A project can make checked the default for its own code, though not for the standard library's, with
the `checked_arithmetic` option of its [config file](/spec/kgvl-project-json.md). As in C#, the context covers only the operators written inside it, not the
bodies of the functions called from there.

The context decides what an overflow does for `+`, `-`, `*`, unary `-`, `++`, `--`, their compound assignments, and
explicit conversions from one integer type to another. It also decides `MinValue / -1` and `MinValue % -1` of a signed
type: in unchecked code they give `MinValue` and 0, and in checked code both throw `OverflowException`. Dividing by zero
throws `DivideByZeroException` in both. These follow the C# standard's division and remainder operators, which leave
unchecked code free to give these results or to throw. KGVL differs there from .NET, which throws in unchecked code
too, and from C#'s compiler, which folds a constant `MinValue % -1` to 0 even in checked code. Shifts and bitwise
operators never overflow.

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


## 64-bit integers.

A `long` is stored as two ints, the halves of its 64-bit two's complement value: `h`, the high 32 bits, read as
signed, and `l`, the low 32 bits, stored as their bit pattern, as a `uint` is. Its value is `h` times 2^32 plus the
unsigned value of `l`. A `ulong` is stored the same way, with `h` a bit pattern too. Below, `x.h` and `x.l` are the
halves of `x`, and `ult(x, y)` is the predicate that `x` is below `y` unsigned, which cannot fail:
`inverted(int_value_check(value: flip(x), test: {min: flip(y)}))`.

In scores, a 64-bit integer takes two scores. In NBT it is an int array, `[I; h, l]`, a single tag that is copied as
one. The `storage` provider reads a half at `path[0]` or `path[1]`, and
`execute store result storage ... path[0] int 1` writes one.

Each operation is a short program of scoreboard operations and `compute` commands working on the halves. A `long`
lies within an `int`'s range exactly when `h` is the sign of `l`: 0 with `l` at least 0, or -1 with `l` below 0.

Measured as for the table above, in a run where `scoreboard players operation` took 0.27 µs:

| Operation | Commands | µs |
|---|---|---|
| `a < b`, as one predicate | 1 | 0.9 |
| `r = a + b` | 5 | 2.5 |
| `r = a * b` | 12 | 8 |
| `a / c` and `a % c`, for a constant `c` below 2^15 | 6 | 7.4 |
| `a / b` and `a % b`, for `b` of 2^15 or more | about 42 | 21 |


### Comparison.

`a == b` is `execute if score <a.h> = <b.h> if score <a.l> = <b.l>`. A `long` `a` is below `b` when `a.h` is below
`b.h`, or when the high halves are equal and `ult(a.l, b.l)`. As one predicate:

```
any_of[inverted(int_value_check(value: a.h, test: {min: b.h})),
       all_of[int_value_check(value: a.h, test: {min: b.h, max: b.h}), ult(a.l, b.l)]]
```


### Addition and subtraction.

In unchecked code, scoreboard operations add the halves, wrapping around, and the carry out of the low half is added
to the high half. The low half's sum wrapped around exactly when its new value is below `b.l` unsigned, so `r = a + b`
is:

```mcfunction
scoreboard players operation <r.l> = <a.l>
scoreboard players operation <r.l> += <b.l>
scoreboard players operation <r.h> = <a.h>
scoreboard players operation <r.h> += <b.h>
execute if predicate <ult(r.l, b.l)> run scoreboard players add <r.h> 1
```

In place, `x += y` is the second, fourth and fifth line. Subtraction borrows instead: when `ult(a.l, b.l)`, tested
before the low half changes, 1 is removed from the high half. Testing the signs with three `execute if` lines instead
of the predicate made the addition slower, 3.8 µs against 2.5.

A constant `c` from 1 to 2^31 - 1 needs no predicate. `x += c` is `scoreboard players add <x.l> c`, then
`execute if score <x.l> matches 0..<c - 1> run scoreboard players add <x.h> 1`, so `x++` tests `matches 0`. `x -= c`
first runs `execute if score <x.l> matches 0..<c - 1> run scoreboard players remove <x.h> 1`, then
`scoreboard players remove <x.l> c`.

In checked code, the high half is one node: `add[a.h, b.h, conditional(ult(r.l, b.l), 1, 0)]` for `+`, after the low
half, and `add[a.h, sub(-1, b.h), 1, conditional(ult(a.l, b.l), -1, 0)]` for `-`, before it. The node's exact result
is the high half of the exact 64-bit result, so it fails exactly when that result overflows. A high half of 0 is
common, so the node's success is stored and tested rather than its result. Checked `x += c` first runs
`execute if score <x.h> matches 2147483647 if score <x.l> matches <-c>..-1 run <throw OverflowException>`, and
checked `x -= c` the same with `matches -2147483648` and `matches 0..<c - 1>`.


### Multiplication.

Reading each low half as signed, `a` is `H_a * 2^32 + a.l`, where `H_a` is `a.h`, plus 1 when `a.l` is negative. So
the low half of `a * b` is `a.l * b.l`, and its high half is `H_a * b.l + H_b * a.l + mulhi(a.l, b.l)`, both wrapped
around, where `mulhi(x, y)` is `floor(x * y / 2^32)` of two signed ints. Unchecked `r = a * b` is:

```mcfunction
scoreboard players operation <t> = <a.h>
execute if score <a.l> matches ..-1 run scoreboard players add <t> 1
scoreboard players operation <t> *= <b.l>
scoreboard players operation <u> = <b.h>
execute if score <b.l> matches ..-1 run scoreboard players add <u> 1
scoreboard players operation <u> *= <a.l>
scoreboard players operation <t> += <u>
execute store result score <u> run compute default integer <mulhi(a.l, b.l)>
scoreboard players operation <t> += <u>
scoreboard players operation <r.l> = <a.l>
scoreboard players operation <r.l> *= <b.l>
scoreboard players operation <r.h> = <t>
```

`mulhi` splits each operand into balanced 16-bit limbs, `x = x1 * 65536 + x0`, with `x0` from -32768 to 32767 and
`x1` from -32768 to 32768, so that no partial product exceeds 2^30 and no node fails. It costs 3 µs of the 8:

```
x0 = add[floor_mod(add[floor_mod(x, 65536), 32768], 65536), -32768]
x1 = floor_div(add[floor_div(x, 32768), 1], 2)
mulhi(x, y) = add[mul[x1, y1], floor_div(mul[x1, y0], 65536), floor_div(mul[x0, y1], 65536),
                  floor_div(add[floor_mod(mul[x1, y0], 65536), floor_mod(mul[x0, y1], 65536),
                                floor_div(mul[x0, y0], 65536)], 65536)]
```

In checked code, the product is worked out as above and then tested, before `a` and `b` are overwritten. A float
estimate of the product decides first. It is off by less than a 2^-20 part of the product, so within 2^62 either way
the product cannot have overflowed:

```
s(x) = add[mul[add[from_int(x.h), conditional(x.l < 0, 1.0f, 0.0f)], 4294967296.0f], from_int(x.l)]
execute unless predicate float_value_check(value: mul[s(a), s(b)], test: {min: -2^62, max: 2^62}) run <exact test>
```

The bounds are the floats `-4611686018427387904.0f` and `4611686018427387904.0f`. `s(x)` reads the low half as
signed, so that nothing cancels: from the halves as stored, a small negative `long` such as -5 would be
`-2^32 + (2^32 - 5)`, which floats round to 0. Past 2^62, the exact test divides: the product overflowed unless `r / a`,
divided as below, is `b`, and `-1 * MinValue` always overflows, its `r / a` wrapping around to `b` as well. Checked `*`
runs 13 commands, 10.7 µs against 8.2 µs unchecked in the same run, and near the limit 78 commands, 38 µs.


### Negation.

`-a` has `r.l` as `-a.l`, by `*=` with a constant score of -1, which wraps around, and `r.h` as `-a.h - 1`, plus 1
when `a.l` is 0. In checked code, `r.h` is one node, `add[sub(-1, a.h), conditional(<a.l is 0>, 1, 0)]`, which fails
exactly for `MinValue`.


### Division and remainder.

Signed division works on the magnitudes. The quotient is negated when the signs differ, and the remainder takes the
dividend's sign. A zero divisor throws `DivideByZeroException` first, and in checked code, `MinValue / -1` and
`MinValue % -1` throw `OverflowException` first. Otherwise the magnitude of `MinValue`, 2^63, is divided like any
other, and negating its quotient wraps around to `MinValue`, as unchecked code defines it.

The unsigned division of `a` by `b` takes one of three ways, which a test of `b` picks at run time:
* `b` below 2^15: long division over the four 16-bit digits of `a`. Each step divides the last remainder times 65536
  plus the next digit, which stays below 2^31, with `div` and `mod`. That is six `compute` commands: three store the
  remainders after the first three digits, and three give `q.h`, `q.l` and the remainder.
* `b` from 2^15 to 2^32 - 1: `a.h` is divided by `b` as a `uint`, giving `q.h` and a remainder below `b`. That
  remainder and `a.l` make a dividend whose quotient is below 2^32, divided as below.
* `b` of 2^32 or more: the quotient is below 2^32, divided as below.

A dividend `n` whose quotient by `b` is below 2^32 is divided in two rounds, each estimating the quotient with floats
and subtracting:
1. `q1` is `n / b` in floats, biased low so that it never exceeds the true quotient, and halved to fit an int:
   `from_float(mul[div(float(n), float(b)), 0.4999995231628418f])`, then doubled by `+=` with itself. `n` is reduced
   by `q1 * b`, worked out exactly by the multiplication above.
2. `q2` is estimated in the same way from what is left of `n`, with the factor `0.9999990463256836f` and no
   doubling, and `n` is reduced by `q2 * b`.
3. If `n` is still `b` or more, `b` is subtracted once more. The quotient is `q1 + q2`, plus 1 in that case, and what
   is left of `n` is the remainder.

Here `float(x)` is `add[mul[u(x.h), 4294967296.0f], u(x.l)]`, and `u(v)`, the float of a half's unsigned value, is
`conditional(v >= 0, from_int(v), add[from_int(v), 4294967296.0f])`.

The floats only decide how much each round subtracts, and every subtraction is exact. An estimate is never above the
true quotient and falls short of it by less than a 2^-19 part of it, plus the rounding down. So the first round leaves
less than 8,200 times `b`, the second less than twice `b`, and the last step always finishes the division. In a model
of the providers with Java's float rounding, a million divisions came out exact, the last step subtracting in 414 of
them, and 150 more came out exact in game. The division by `b` of 2^15 or more runs about 42 commands, in a shared
function.


### Shifts by a constant.

On a half, `x >>> j` for `j` from 2 to 30 is `floor_mod(floor_div(x, 2^j), 2^(32-j))`. 2^31 is no int, so `x >>> 1`
is `floor_div(x, 2)`, plus 2^31 as `MaxValue, 1` when `x` is negative, and `x >>> 31` is 1 when `x` is negative,
else 0. Likewise `x >> j` is `floor_div(x, 2^j)`, and for 31 the sign of `x`, 0 or -1. Multiplying a half by 2^k
wraps around as a scoreboard `*=` with a constant score, 2^31 being the score `MinValue`, which has its bits.

For a shift by `k` from 1 to 31:
* `a << k`: `r.l` is `a.l * 2^k`, and `r.h` is `a.h * 2^k` plus `a.l >>> (32 - k)`, the bits that cross over.
* `a >> k` of a `long`: `r.h` is `a.h >> k`, and `r.l` is `a.l >>> k` plus `a.h * 2^(32 - k)`, wrapped around.
* `a >>> k`, and `>>` of a `ulong`: as `>>`, but `r.h` is `a.h >>> k`.

From 32 to 63, the halves move: `a << k` is `r.h = a.l * 2^(k - 32)` and `r.l = 0`; `a >> k` is
`r.l = a.h >> (k - 32)` and `r.h` the sign of `a.h`, 0 or -1; `a >>> k` is `r.l = a.h >>> (k - 32)` and `r.h = 0`.


### Conversions.

* From `int` and the smaller signed types, `l` is the value and `h` its sign, 0 or -1. From `uint` and the smaller
  unsigned types, `h` is 0.
* To `int`, `uint` and the smaller types, unchecked code takes `l`, converted as from an `int`. Checked code throws
  `OverflowException` unless the value lies in the target's range: for `int`, `h` is `l`'s sign; for `uint`, `h` is
  0; for a smaller type, `h` is `l`'s sign and `l` is in the type's range. A `ulong` must also have `h` at least 0,
  and `l` at least 0 for the signed types.
* Between `long` and `ulong`, the halves stay. Checked, `h` must be at least 0.


### Unsigned 64-bit integers.

A `ulong` uses all of the above, with these differences:
* The high halves are compared unsigned too, `ult(a.h, b.h)` in place of `a.h` below `b.h`.
* Checked `+` and `-` work on the flipped high half, `flip(add[flip(a.h), flip(b.h), MaxValue, 1, carry])` and
  `flip(add[flip(a.h), sub(-1, flip(b.h)), 1, MinValue, conditional(ult(a.l, b.l), -1, 0)])`, which fail exactly on
  unsigned overflow.
* Division needs no signs, and `>>` shifts in zeros.
* As in C#, a `ulong` has no unary `-`.


## Bitwise operators.

No number provider works on bits, so the bitwise operators are built from `floor_div`, `floor_mod`, `mul` and `add` on
ints. As in C#, the smaller types are converted to `int` first. A `uint` has the bits of an `int`, and `long` and
`ulong` apply the `int` forms to each half, except for shifts, which move bits between the halves. None of these
operators can overflow, so checked and unchecked code compile them the same.

Measured as for the tables above, in runs where `scoreboard players operation` took 0.26 µs:

| Operation | Commands | µs |
|---|---|---|
| `r = x & 255`: a copy, then `%=` by a constant score | 2 | 0.58 |
| `x & 0x00FF0000`, one run of 1s | 1 | 0.68 |
| `x ^ 0x0F0F0F0F`, eight runs | 1 | 1.7 |
| `a & b` of two variables | 1 | 3.4 to 5.8 |
| `r = x << k` by a variable count: the power, a copy, `*=` | 3 | 1.5 |
| `x >> k` by a variable count | 1 | 0.74 |
| `x >>> k` by a variable count | 1 | 1.0 |


### Fields.

The bits of a mask fall into runs of 1s and runs of 0s. Bits `i` to `j - 1` of `x`, in place, are one field:
`mul[floor_mod(floor_div(x, 2^i), 2^(j - i)), 2^i]`, or `mul[floor_div(x, 2^i), 2^i]` for the run that holds bit 31,
which keeps `x`'s sign. Two runs would need 2^31, which is no int, so they test the sign instead: bit 31 alone is
`conditional(x >= 0, 0, MinValue)`, and bits 0 to 30 are `conditional(x >= 0, x, add[x, MaxValue, 1])`. Fields of
different runs share no bit, so one `add` node puts them together.


### With a constant.

With a constant mask `m`, each operator is one `compute` with a field for each run:
* `x & m` adds `x`'s fields where `m` is 1.
* `x | m` adds `x`'s fields where `m` is 0, and `m`.
* `x ^ m` adds `x`'s fields where `m` is 0, and its complemented fields where `m` is 1:
  `mul[sub(2^(j - i) - 1, floor_mod(floor_div(x, 2^i), 2^(j - i))), 2^i]`, or `mul[sub(-1, floor_div(x, 2^i)), 2^i]`
  for the run that holds bit 31, with bit 31 alone as `conditional(x >= 0, MinValue, 0)` and bits 0 to 30 as
  `sub(MaxValue, <bits 0 to 30 of x>)`.

A mask of the low `k` bits needs no field: `x & (2^k - 1)` is `floor_mod(x, 2^k)`, or in place a scoreboard `%=` by a
constant score of 2^k.


### Two variables.

`a & b` is one `compute`. For each of the 31 low bits it adds `conditional(<bit i of a is 1>, mul[<bit i of b>, 2^i],
0)`, bit `i` of `x` being `floor_mod(floor_div(x, 2^i), 2)`, and for bit 31 it adds
`conditional(all_of[a < 0, b < 0], MinValue, 0)`. Reading `b`'s bit only where `a` has a 1 makes it cheaper the fewer
bits `a` has: 3.4 µs with 2 of the 31 set, 4.9 with 20 and 5.8 with all 31. Adding every pair of bits regardless took
5.3 µs, and lookup tables of 4-bit pieces, nine commands, took 10.8 µs.

`a | b` is `a + b - (a & b)` and `a ^ b` is `a + b - 2 * (a & b)`, as scoreboard operations, which wrap around where
the sum does not fit. When range analysis bounds one operand to 0 to 2^k - 1, only the bits below `k` are needed, and
with a constant operand the forms above apply.

`~x` is `sub(-1, x)`, which cannot fail, or in place `*=` by a constant score of -1 and
`scoreboard players remove <x> 1`.


### Shifts.

As in C#, a shift uses only the low 5 bits of its count, or the low 6 for a 64-bit integer. By a constant `k`:
* `x << k` is `*=` by a constant score of 2^k, which wraps around, 2^31 being the score `MinValue`.
* `x >> k` is `floor_div(x, 2^k)`, and for 31 the sign of `x`, 0 or -1.
* `x >>> k`, and `>>` of a `uint`, is as for a half of a 64-bit integer, in "Shifts by a constant".

By a variable count, `pow` gives the power of two. With `n = floor_mod(k, 32)`:
* `x << k` is `*=` by `conditional(n == 31, MinValue, pow(2, n))`.
* `x >> k` is `conditional(n == 31, <x's sign>, floor_div(x, pow(2, n)))`.
* `x >>> k` is `floor_mod(floor_div(x, pow(2, n)), pow(2, sub(32, n)))`, with 0, 1 and 31 as for a constant.

A 64-bit integer shifted by a variable count takes `n = floor_mod(k, 64)` and the forms of "Shifts by a constant",
those below 32 or those from 32, picked by `execute if score <n> matches ..31` and `32..`, with the powers from `pow`
of `floor_mod(n, 32)`. A count of 0 moves no bits across: the bits `a.l >>> (32 - n)` and the factor `2^(32 - n)` are
0 there, as a shift by 32 would be read as a shift by 0.
