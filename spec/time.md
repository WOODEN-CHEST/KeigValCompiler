# Time.

How time is handled in the datapacks.


## Stopwatch.

Minecraft provides a stopwatch command which can be used to measure real world time.

The standard library thus provides the `TimeSpan` and `Stopwatch` classes.

### Reading a Minecraft stopwatch.

When a stopwatch time with the `stopwatch` command into a TimeSpan or Stopwatch class, an attempt is made to get the
more precise (in terms of decimal digits) measurement of the stopwatch. The way to query 
the amount of time is to store the result somewhere. The returned value can be scaled.
Since the returned value is an integer, the precision is limited.

The way it is done is that the first attempt is made to read the time with a scale of `1_000_000_000`. 
If this reached the 32-bit signed integer positive limit (meaning the value was too big),
the next attempt is made with `100_000_000`, then `10_000_000` and so on.

This is done until a value is found which allows storing the entire time without overflow. 
This is then used further in commands as needed, though typically the time is stored as a
double in NBT storage, without scaling (so it is scaled back down from the integer).

The scaling may also go into fractions, meaning scaling by `0.1`, `0.01`, `0.001` and so on, and that is handled too.
The `Stopwatch` class and functions which cannot return accurate `TimeSpan`s also indicate in their documentation
about their precision limits, to not confuse developers.


## Timespan.

The `Timespan` class represent some time interval. It is represented in NBT as a 
compound containing the number of days, hours, minutes, seconds, milliseconds, microseconds and nanoseconds.

It has operator overloads to do math with other timespans, multiply or divide by a value, and it has methods to add
or subtract time intervals based on a time unit, such as `AddSeconds`.


## TimeOnly.

A 24-hour day time. Usually retrieved from either a command block's output or player profile skin data.


## DateTime.

A date and day time in a single class.