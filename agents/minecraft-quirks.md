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

In 26.3, every top-level execution starts with `max_command_sequence_length` (65,536 by default) of quota: a command
typed in chat or the console, each function in the `#minecraft:tick` and `#minecraft:load` tags, and each scheduled
function. Each command costs 1, each modifier of an `execute` 1 more and each function call 1, so
`execute store result score ... run compute ...` costs 2. When the quota runs out, the rest of the execution is
skipped and only the server log says so. The queue also holds at most 10,000,000 entries, which no game rule changes.

This rule and `max_command_forks` are read only when a top-level execution starts, so a change applies from the next
one. A function listed first in the tick or load tag can therefore raise the limit for the functions after it, and
one listed last can restore it. This does not work with `/function #tag`, which runs the tag's functions inside the
caller's execution.

Functions in a tag run in the order they are listed, with lower-priority packs first and a nested `#tag` expanded
where it appears; `"replace": true` drops the entries of earlier packs. A function listed twice runs only once, at
its first position. If a required function is missing or fails to compile, the whole tag is dropped.

Game rule names are snake_case, like `max_command_sequence_length`; the old camelCase names are not accepted.