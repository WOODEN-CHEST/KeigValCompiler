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