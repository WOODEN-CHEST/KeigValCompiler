# Integers.

Detailed explanation on how integers are handled in the language and datapacks.

## Signed 32-bit integers.

Signed 32-bit integers are the simplest. They are represented as either scoreboards, or NBT integers.

Math with them is done with either scoreboard operations, or number providers.
Scoreboard operations are used if the operands already are in a scoreboard and don't need to be pulled from



### Division
Scoreboard division rounds down, while programming languages typically round towards 0.
To rounds towards 0, division uses number providers, since those do round towards 0.
There is also an extra check done to see if the denominator is 0, and throw an exception if it is.