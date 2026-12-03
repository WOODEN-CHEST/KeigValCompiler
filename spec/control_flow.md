# Control flow.

Control flow in the datapack is handled with `execute if | unless` and `return`.

A KGVL function does NOT correspond 1:1 in count with datapack functions.
Datapack functions are created to maximally reduce the amount of repeated condition tests and code ran.

For example, instead of doing
```mcfunction
exercute if A do X
execute if A do Y
execute if A do Z
```

a single function is made, and thus the code then becomes

```mcfunction
execute if A run function X

# Function X:
X
Y
Z
```


## `If`, `else`
### `if`
If statements are handled as simple `execute if | unless`. The prerequisites are calculated, and the final
test is made in a single execute. If it succeeds, then the function is executed.


### `else`.
If the code is `if (...) { } else { }`, then the else is handled as unconditional code after the if's `execute`,
and the `execute if` that precedes the else branch turns its ending into `run return run ...` so that the last line
isn't executed if the `if` branch is taken.


### `if else`.
If there are `if else` statements, like `if () {} else if () {} else {}`, then each `else if` is just another
`execute if` with any extra calculations needed in-between. If it's not the last branch if the if statement, then
it also ends with `run return run ...`.


### If code follows the conditional statement.
If there is more code that follows after the conditional statement AND the conditional statement has more
than one branch, then the whole conditional statement is placed into a function of its own, in which the branches
end with `run return run ...` as above. The code that follows runs once that function returns, whichever branch
was taken.


### `return` inside a branch.
A branch placed into a function of its own may hold a `return` of the KGVL function. The datapack function calling
the branch then returns too, which the branch tells it by its own return value:
* A branch with no `return` in it is called with `execute if ... run function ...`.
* A branch which returns on every path is called with `execute if ... run return run function ...`, and each of its
  paths ends with `return run ...` giving the returned value.
* A branch which returns on some paths puts the returned value into the KGVL function's result score and returns 1
  where it returns, and ends without a `return` elsewhere. It is called with
  `execute if ... if function ... run return run scoreboard players get <result>`, or with `run return 1` where the
  code calling it is itself in a branch, which passes the return on in the same way.


### One command each.
An `if` and `else` whose branches are one command each, both giving the same variable a value, as a `?:` does, may
instead run the `else` branch's command first and then the `if` branch's under the condition, as in
`scoreboard players set <m> 2` followed by `execute if ... run scoreboard players set <m> 1`, which needs no function.
This is only done where the `else` branch's command changes nothing the condition or the `if` branch reads, so that
`r = c ? r + 1 : 5` keeps its function, and where the condition calls no function, which would otherwise run after
the `else` branch's command.



## Switch statements.
Switch statements on non-numeric types are simply handled as chained `if, else if, else` statements.

Switch statements on numeric types with < 4 cases are also handled the same.

On 4+ cases on such statements, the cases are ordered by the required value in ascending order, then
a binary search is done the value to most efficiently find the right case. It divides the cases into 2
branches, one below the median value and one at or above it. If there is an even number of cases, the median
value is the higher one. Then, it keeps dividing the cases into the median halves until it reaches
a moment where it can do individual case tests. This would result in 2 case tests per `mcfunction`.

For `string` and `enum` switch statements with more than 8 cases, a table is used. The required string and enum
names are stored under a tag under the main NBT storage's `SwitchCases` tag. In this `SwitchCases` tag are once again
generated names for each use-case in the KGVL code. They use objective names, so something like `SwitchCases.a9BC`.
Under these tags are compounds where the keys are the required case values, and values are the mcfunction names.



## While loops.
While loops are recursive mcfunctions which reuse their local variables.
Small loops may be unrolled.

Each iteration is a call of the loop's function, which calls the function again for the next iteration while the
loop's condition holds. When the loop holds a `return` of the KGVL function, that call is `return run function ...`,
so that what the last iteration returns reaches the code that started the loop directly, which tests it as it tests
a branch. `break` ends the loop with `return 0`, and `continue` goes on to the next iteration as the end of the body
does.

A branch of the loop's body placed into a function of its own may hold a `break` or a `continue` of the loop. Such a
branch returns 1 whichever way it leaves, and the iteration calling it stops there. A `continue` in it first goes on
with the loop itself, running a `for` loop's operations and calling the loop's function for the next iteration, so
that `break` and `continue` give the iteration the same signal. Where the loop can also return from the KGVL function,
an outcome score tells the code that started the loop what happened: a branch sets it to 1 where it returns, after
putting the value into the result score, and to 0 where `break` ends the loop, and a `continue` sets it to what the
next iteration gives; the iteration then returns the outcome score's value. None of this runs on a path which leaves
no branch.



## For loops.
For loops are the same as while loops, just with variable creation at the start and operations at the end.


## Function calls.
A function's parameters and local variables of the kinds kept in scores, integers, chars and booleans, are scores of
its own. A call writes its arguments into the called function's parameter scores and runs `function ...`. A result
kept in a score is the function's return value: the function ends with `return run ...` giving it, and the caller
stores it with `execute store result score ... run function ...`, or tests it with `execute if function ...` where
it is a condition. A function returning nothing is called with `function ...` alone.

A function keeps its values in its own scores across a call which cannot lead back to it, and saves nothing.


## Recursion.
Recursion is handled with recursive mcfunctions.
Local variables are achieved for scoreboards by saving them on a stack. Before a call which can lead back to the
calling function, the values it still needs after the call are saved onto the stack, and after the call they are
read back and taken off it. A call through `virtual`, an interface or a delegate counts as one which can lead back
when the compiler cannot tell where it goes.

The stack is the main storage's `Stack` list. Each entry is a compound, a frame, holding the saved values under
generated keys, and the last one, `Stack[-1]`, is the current one.

Measured with a recursive Fibonacci function, the stack costs about 2.4 µs a call. Scores named for each depth by
macros cost 4.1 µs there, and 36 µs a call at a depth of 100, since a macro function keeps the commands of only its
last 8 sets of arguments, and parses its commands again for any other.


## What the game provides.
In Minecraft 26.3:
* `return run <command>` ends the function before it runs the command, whose result becomes the function's. So
  `return run function ...` gives the caller what the called function returns. When the called function ends without
  a `return`, the function fails, which `execute store` takes as 0.
* `execute store result ... run function ...` stores what the function returns, and stores nothing when it ends
  without a `return`.
* `execute if function ...` passes when the function returns a value other than 0. A function ending without a
  `return` fails, which counts as 0.
* Function calls have no depth limit. Only the command limit and the 10,000,000 entries of the command queue bound
  them.
* An NBT list's elements can be counted from its end: `Stack[-1]` is the last one.