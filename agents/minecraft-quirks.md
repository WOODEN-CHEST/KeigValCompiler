# Things to know about Minecraft commands.

## Compute command and number providers.

In testing, the compute command has been shown to be faster for integer math than chaining scoreboard commands.
Even when there are just 2 operands, the compute command achieves at least the same speed as a scoreboard command.

For this reason it is recommended to use the compute command when doing math with numbers, even simple math.
Scoreboard operations can stay if there is like 1 or 2 operations, but otherwise use the compute command.

https://minecraft.wiki/w/Commands/compute
https://minecraft.wiki/w/Number_provider

The compute command is also what allows to do float math in an efficient manner.
The compute argument of the data command allows storing a float operation's result in NBT data without rounding
to an integer value like the compute command does.

https://minecraft.wiki/w/Commands/data


## Inline number providers, loot tables, predicates, etc.

Inline definitions for definable items like loot tables, predicates and number providers exist, meaning that
instead of having to create a file for each one, they can be inlined into the command.

This, in combinations with macros, allows making dynamic definable items which can change during runtime.

Limited performance tests have been done on if inlining a definition affects the performance. The only
test done with number providers showed than inlines are as fast as file definitions, meaning that inlines
can safely be made without affecting performance. For simplicity reasons, this can be assumed for other definable
items too.


## Creating and removing scoreboard objectives.

In 26.3, creating an objective is cheap at any scoreboard size, but removing one visits every score holder on the
whole scoreboard: every fake player, player and entity with a score in any objective, from any datapack. That costs
roughly 10 ns per holder when the scoreboard is in the CPU cache and 40 to 65 ns when it is not. At a few removals
per tick that is under 1% of a tick with 1,000 holders, 1 to 5% with 10,000 and about 40% with 100,000. The number
of objectives barely matters, and nothing that runs every tick iterates dummy objectives.

Holders whose only score was in the removed objective stay on the scoreboard, empty, until the server restarts or
`scoreboard players reset <name>` removes them. A fixed set of names is harmless, but names that vary at runtime
(made by macros, or many different entities) pile up and make every later removal slower.

Commands look an objective up by name each time they run, so functions keep working after it is removed and created
again. A name chosen at runtime needs macros, and a macro function keeps only its last 8 sets of arguments parsed.
An objective that exists when the world saves is saved with its scores; after a restart adding it fails and the old
scores remain, so remove it before adding it.

To clear a few temporary scores, resetting or overwriting them is cheaper than removing and recreating the objective.
While any objective is displayed, a reset that leaves a holder with no scores sends a packet to every online player.


## Command quota and function tags.

In 26.3, every top-level execution starts with `max_command_sequence_length` (65,536 by default) of quota, at least 1: a
command typed in chat or the console, each function in the `#minecraft:tick` and `#minecraft:load` tags, and each
scheduled function, whose own call costs 1 of it. Each command costs 1 and each condition or store of an `execute` 1
more, so `execute store result score ... run compute ...` costs 2, and a condition which fails still costs its 1.
`function` and `return` cost nothing themselves: each call of a function costs 1, `return run <command>` costs what its
command does, and `return <n>` nothing. So `function f` costs 1 and then what `f` runs. When the quota runs out, the
rest of the execution is skipped and only the server log says so ("Command execution stopped due to limit"); the tag's
next function still runs, with a quota of its own. An execution whose last command uses up its quota exactly is stopped
and logged so too, as the ends of its functions are still queued, though every command has run (seen in game): an
execution has to cost less than its quota to end without that line. The queue also holds at most 10,000,000 entries,
which no game rule changes: a command queuing past that empties the queue, and the rest of the execution is skipped as
when the quota runs out, the log saying "Command execution stopped due to command queue overflow". Deep recursion queues
the rest of each level's lines, so it can reach this before the quota, and what runs after cannot tell the two apart.

This rule and `max_command_forks` are read only when a top-level execution starts, so a change applies from the next
one. A function listed first in the tick or load tag can therefore raise the limit for the functions after it, and
one listed last can restore it. This does not work with `/function #tag`, which runs the tag's functions inside the
caller's execution.

Functions in a tag run in the order they are listed, with lower-priority packs first and a nested `#tag` expanded
where it appears; `"replace": true` drops the entries of earlier packs. A function listed twice runs only once, at
its first position. If a required function is missing or fails to compile, the whole tag is dropped.

Game rule names are snake_case, like `max_command_sequence_length`; the old camelCase names are not accepted.
`max_command_sequence_length` takes any value from 0 to 2,147,483,647. `gamerule <rule>` alone gives the rule's value
as its result, so `execute store result storage ... int 1 run gamerule max_command_sequence_length` saves it, and
setting a rule to the value it holds fails ("Game rule ... is already set to ...").


## Failing commands and what operators see.

In 26.3, a command which fails in a function, as `data remove` of a missing tag or `schedule clear` of nothing
scheduled does, ends only itself, and the function goes on. The functions of a tag and scheduled functions run with
the server's source, its output suppressed, and `/function` runs a function's commands with output suppressed too, so
an operator sees none of their failures, only `Function ... returned <n>` when it returns a value. `say` still reaches
every player and the server's log, from a function of a tag as `[Server] <message>`. `tellraw @s` reaches the player
running the function, and fails when the console runs it.


## Schedules.

In 26.3, `schedule function <f> <n>t append` keeps the runs of `f` already scheduled, but the queue holds one run of a
name per tick, so scheduling `f` again for the same tick changes nothing. A tick's functions run in the order they
were scheduled, each a top-level execution of its own with the server's source. `schedule clear <f>` removes every run
of `f`, and fails when there is none.


## Function calls and returns.

In 26.3, what a function gives its caller is what its `return` gives:
- `execute store result|success ... run function f` stores what `f` returns. When `f` ends without a `return`,
  nothing is stored and the target keeps its value. `return fail` stores 0 into both.
- `return run <command>` ends the function before running the command, whose result becomes the function's. So
  `return run function g` is a tail call: what `g` returns goes straight to the function's caller. When `g` ends
  without a `return`, the function fails, which a store takes as 0.
- `execute if function f` passes when `f` returns a value other than 0. A function ending without a `return` fails,
  so `unless function f` passes then, as it does for `return 0` and `return fail`.
- `scoreboard players add`, `scoreboard players remove` and `scoreboard players operation` give the target's new
  value as their result.
- `execute store result|success ... if <test> if <test>` stores only when the command reaches its last test: when a
  test before it fails, nothing is stored and the target keeps its old value, while a failing last test stores 0. A
  score meant to hold whether several tests pass is therefore set to 0 first, then to 1 under the tests, unless one
  test decides it.
- Calls have no depth limit: only the queue's 10,000,000 entries and the command quota bound them.

Measured on a Paper 26.3 server, each call with a callee returning at once: `function f` 0.28 µs,
`execute if function f` 0.36 µs, `execute store result score ... run function f` 0.47 µs. A tail call costs about
0.1 µs more than a plain nested call.


## Macros.

A macro argument which is an int tag is put into the line as its digits, as SNBT writes an int, and a string tag as its
text. When an argument is missing, the call fails without running the function, which in a function is one failed
command. `function <f> with storage <namespace>:main` gives the whole storage as the arguments.

A macro function keeps the commands made from its last 8 sets of arguments. A call with another set parses every
macro line of the function again, about 5.3 µs a line, while a call with a kept set costs about 0.23 µs more than a
plain call. Names made by macros per recursion depth therefore stay cheap only while the depth stays within 8: at
depth 100, an objective per depth cost 36 µs a call, while saving the values on an NBT list in storage cost 2.7 µs.


## Lists in storage.

`data modify storage ... append`, `prepend` and `insert` make the list at their path when there is none, so
`append` to a missing `Stack` starts it.


## Testing storage.

`execute if data storage <id> <path>` passes when the path holds a tag. A path which starts with a compound,
`{<key>:<value>}`, matches the storage's root when the root holds each entry: a compound holding at least the entries
given, a list at least the elements, and any other tag equal. So
`execute if data storage <namespace>:main {Stopped:"<id>"}` tests the value of one key at the root. An `execute` may
end with either test.


## Numbers as text.

`data modify ... set string` of a number tag writes the tag as SNBT text, so an int tag becomes its digits without a
macro: `-1234` becomes `"-1234"`. Other number tags keep their suffix: a byte `7b` becomes `"7b"`.