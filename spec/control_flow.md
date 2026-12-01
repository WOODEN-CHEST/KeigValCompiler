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
than one branch, then an extra scoreboard is used to test if the conditional statement has already executed.
At each branch, an additional test is done first to see if a branch was already taken. Once one is taken,
the scoreboard is set to true to indicate that no more branches should be taken.

The branch taken scoreboard may be reused in a function to reduce scoreboard count, but separately
for each nesting level.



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



## For loops.
For loops are the same as while loops, just with variable creation at the start and operations at the end.


## Recursion.
Recursion is handled with recursive mcfunctions.
Local variables are achieved for scoreboards by 