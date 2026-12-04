# Datapack runtime.

This describes how the compiled datapack behaves at runtime.



## Datapack structure.

The datapack is written into a directory of its own, named after the project, in the project's output directory (see
the [project's config](/spec/kgvl-project-json.md)). Beside its `pack.mcmeta`, the compiler writes a `kgvl-build.json`
file, which the game does not read, holding the version of the compiler. Before writing, the compiler empties a
directory which holds that file, so that nothing of an older build is left behind, such as a tick tag which would keep
running its functions. It refuses to write into a directory which is not empty and does not hold that file, so that
it never deletes files it did not write.

The generated datapack's directory gets a `pack.mcmeta` file which contains meta data about the datapack.
It always defines the min and max formats of the datapack as the ones the compiler targets, 121 for Minecraft 26.3,
and its description is the project's:
```JSON
{"pack":{"description":"<the project's description>","min_format":121,"max_format":121}}
```

Then, in the `data` directory, there are 2+ directories: the `minecraft` data directory, and the
`{project_namespace}_main` directory which is the main module of the generated packs.

Any additional modules may be added if needed. The `{project_namespace}_admin` module holds the
[admin functions](#admin-functions).

The generated pack omits all data and functionality which the user code does not use. That means that, for example, if the
user does not use any math functions in their code, the datapack will contain no math function implementations, even if they
are in the standard library.

The same holds for the runtime this file describes: each part of it is only generated when the code needs it. A pack
whose code needs none of it, such as one whose `Main` only sends a message, is its `pack.mcmeta`, its load tag and one
function.


## Load and tick.

The datapacks' first entry point is the functions called in the load tag.
The function called by load is the source code's `Main` function, not the tick one. To have a ticking datapack,
the user must subscribe to the server's tick event.

The main function can be placed in any class. It has to be called `Main`, 
be static, and have either no parameters or a single parameter of type `DataPackEntryArgs`.
The `DataPackEntryArgs` class, in the `KGVL.Server.Pack` namespace, contains arguments for that specific datapack.
There are none, so it has no members.
Which class contains the `Main` function is specified by the [project's config](/spec/kgvl-project-json.md).
If the config names no class, it is the class holding the only `Main` function of the project's code, and it is an
error if there is none or more than one.


The datapack initially defines 3 functions each in the load and tick tag of the `minecraft` namespace, not replacing existing ones.
The load tag holds a fourth, before its last, which raises the command limit for it (see
[operation end](#operation-end)).
The tags are `data/minecraft/tags/function/load.json` and `tick.json`.

Like the rest of the runtime, each of these functions is only generated when what it does is needed. The command limit
is only raised when the compiler cannot show that the operation stays within it, and the tick tag only exists when
something runs every tick. The compiler shows that the operation stays within the limit when no function it runs holds
a loop or a call which can lead back into it, and the most commands it can run, counting every branch as taken, is
within both the project's limit and 65,536, the game rule's default, which the compiler takes as the world's own limit.

For both load and tick, the 3 functions are like start, execute and stop functions. The first one begins the operation,
the second one executes it, and third one ends it.

The following operation start, middle and end descriptions state that the mcfunction files do, not the KGVL code.

Each of these functions first checks the main storage's `Stopped` tag. While it holds the identifier of this build
of the datapack, the datapack has [stopped for good](/spec/exceptions.md), and the function does nothing more. The
start function removes a `Stopped` tag which another build left, and the `StoppedBy` tag beside it.


### Operation start.
At the start of the operation, the goal is to ensure that the `max_command_sequence_length` gamerule allows executing all commands
in the datapack without issue. 
It is set to the project's command limit, 33,554,432 unless the [project's config](/spec/kgvl-project-json.md) gives
another, so that code which never ends stops after that many commands.

There are 2 problems here to solve when ensuring this:
1: Changing the max sequence length during a function does not change that call stack's max sequence length.
2: The users of the world may want to have their own sequence lengths. They are global, so this datapack changing
it could affect other unrelated functionality in the world.

**The fix to the 2nd issue is storing the sequence length at the start of the operation and restore it at the end.**
The current sequence length is queried and stored in the main NBT storage's `SavedMaxSequenceLength` int property.
Using a macro, the score value is restored in the end function, and storage data deleted. It is not stored while
`SavedMaxSequenceLength` is still there, as an operation which never reached its end leaves it, so that the world's own
value is the one kept.

**The fix to the 1st issue is to split the sequence length storing and updating into separate call stacks.**
The split is done in the load and tick tags, as Minecraft creates a new call stack for each called function in a tag.s

At the very end of this function, a special scoreboard tag (also with a generated name) 
is used to track if the main function completed its run without encountering a sequence limit.
It's set to 0 to indicate false.


### Operation middle.


#### Load
At the start of the `load` operation, it checks if the datapack is already running.
This is controlled with a boolean scoreboard (also generated name). The scoreboard is set to 1 at this point UNLESS
it already is non-zero. 

If it's non-zero, the entire load function executes a different branch of code than normally,
then returns and does nothing else, because the datapack already is running.**

**The different branch of code does this, in the following orders:**
* Invalidate the loaded datapack cache.

**If the datapack wasn't already running and the flag wasn't non-zero, then the following is done:**
* The `RunTime` stopwatch is created if it doesn't already exist. Measures duration of the current run.
This measures time since the datapack last began running. Reloads don't reset it IF the datapack doesn't stop
running between them.

**For both branches, the following is done:**
* The `LoadTime` stopwatch is removed if existing, then created. Measures load operation time.
* The `TimeSinceLoad` stopwatch is removed if existing, then created. Measures time between reloads.

Then the normal Main function code is executed. If a blocking function is entered while in the Main call stack,
then the mcfunction code saves some marker to indicate where to continue from, and
returns back to the root of the load call stack. The KGVL code, when unblocked, is continued later from a `tick` function.
This is a KGVL abstraction.

At the end of the operation, after normal code has ran, in the following order:
* The `LoadTime` stopwatch is read into the main storage's `Timings.Load` NBT data as a timespan.


#### Tick
**At the start of the `tick` operation, before anything runs, the following is done:**
* Results from command block operations are collected and the queue is emptied, command blocks removed.
* The `TickTime` stopwatch is removed if existing, then created. Measures tick operation time.

Then the middle operation executes all its normal code. If blocking code is entered, the mcfunction, just as load,
saves a marker, returns to the root and executes the end of the middle operation. In KGVL, the code still stays
at that blocking location.

At the end of the `tick` operation, after normal code has ran, in the following order:
* The `TickTime` stopwatch is read into the main storage's `Timings.Tick` NBT data as a timespan.


#### Both.

At the very end of the operation, after everything else,
the sequence limit tracking scoreboard is set to 1 to indicate that the commands have ran.


### Operation end.

The following is also done, before the sequence reset, in the following order:
* Entity and block NBT cache is cleared.

The sequence length is read again, and, using a macro, the sequence length is restored to the read value.

Lastly, it checks the sequence limit scoreboard. If it's still 0, this means that the limit was reached.
The datapack throws a `CommandSequenceLengthLimitReached` error, which goes uncaught, thus stopping the datapack.
Its message, sent with `say`, reads `Unhandled exception. CommandSequenceLengthLimitReached: the datapack's operation
was stopped by its limit of <limit> commands, or by more than 10,000,000 queued, as deep recursion queues them. Run
"function <namespace>_admin:resume" to start it again.`, and the mark's `StoppedBy` tag holds
`CommandSequenceLengthLimitReached`. The game also stops an operation when more than 10,000,000 commands wait in its
queue, as very deep recursion leaves them, and the scoreboard is then still 0 too: the datapack cannot tell the two
apart.

Before the end function, the load tag runs a function which raises the command limit for it. The end function's own
commands are known when compiling, so the most of them it can run is too, its cleanup included, however many objectives
the program has. The function sets the game rule to one more than that number, which the end function then runs with,
since the game reads the rule when each function of the tag starts; one more, as the game also stops an execution which
uses up its quota exactly, while the ends of its functions are still queued. It first ends when the `Stopped` tag holds
the identifier of this build, as the others do, and it only sets the rule when `SavedMaxSequenceLength` is there, so
that the end function can always restore the world's own value: with a world limit so small that the start function
could not save it, nothing changes. The project's limit is at least 256, as the operation's own commands need some of
it.


### Main load function.

The main load function creates all scoreboards, NBT data and other things needed by the datapack to exist.
It then executes the `Main` function.


### Blocking functions.

A blocking function being called in either tick or main drastically changes what they do.
A `blocking` function is similar to threading functions which sleep the thread until some event is raised
and the thread comes back. In this context, the server keeps ticking and running until some criteria is met,
when the control is returned to the datapack. This is not done by disabling or enabling the datapack, rather
with simple control flow.

A blocking function in something like the `load` function means that the load, in mcfunction, finishes running,
but in KGVL it's still mid-operation and waiting for that unblock event. Because of this, the previously mentioned
things like the datapack running scoreboard is kept true while the KGVL version of the `Main` function hasn't
returned. The stopwatches for the `tick` and `load` operations are there for profiling reasons and thus work
on the actual, real load and tick functions, not the KGVL abstractions.


## Admin functions.

The datapack's admin module, `{project_namespace}_admin`, holds functions for the server's operators to run with
`/function`, which act on the datapack itself. The compiler writes them for the runtime: they are not functions of the
KGVL code, which cannot call them, and they have plain names rather than [generated ones](/spec/naming.md), since
operators type them. Like the rest of the runtime, each is only in the datapack when the datapack has what it acts on,
so a datapack whose code needs no runtime, such as one whose `Main` only sends a message, has none.

* `status` tells whether the datapack is running, has ended or is stopped, which uncaught exception stopped it, and the
  identifier of its build.
* `resume` removes the `Stopped` mark (see [exceptions](/spec/exceptions.md)) and starts the datapack at the next tick,
  by scheduling the load operation's functions in their order. A scheduled function runs as a top-level
  execution of its own, as a function of the load tag does, so no datapack has to be reloaded. It also cancels what
  `stop`, `kill` or `uninstall` left for the next tick.
* `stop` asks the program to stop, as Ctrl+C asks a console program. The program is told by an event it can handle,
  as C#'s `Console.CancelKeyPress` lets a console program handle Ctrl+C, and when it does not handle it, it stops as
  with `kill`.
* `kill` ends the program at once, whatever it is doing: none of its code runs after that, its scheduled functions are
  cleared, the command limit is restored when a raised one is still saved, and the runtime's shutdown code removes its
  data.
* `uninstall` removes everything the datapack keeps in the world, its `Stopped` mark included, so that its files can be
  deleted leaving nothing behind. It restores the command limit first when a raised one is still saved.

`stop` and `kill` leave the `Stopped` mark, its `StoppedBy` tag holding `stop` or `kill`, so the datapack stays stopped
through reloads until `resume`.

An operator runs these functions under the world's own command limit, which can be too small for removing the
datapack's data, so `stop`, `kill` and `uninstall` each do at once only what ends the program, and leave the rest to a
function they schedule for the next tick, which runs as a top-level execution of its own. At once, each sets the
`Stopped` mark, its `StoppedBy` tag holding `stop`, `kill` or `uninstall`, clears the schedules of the load operation's
functions and of what any of the three left for the next tick, saves the command limit as the load operation's start
does, and raises it to one more than the most the scheduled function can cost, as the function before the load
operation's end does, unless it is that high already: the limit is never lowered, since all other code in the world
runs under it until the next tick. The scheduled function restores the limit, removes the datapack's data, and, for
`uninstall`, the mark. Of `stop`, `kill`, `uninstall` and `resume`, when several run before the next tick, the last one
run is the one that takes effect.

`status` answers the operator who ran it with `tellraw`, and returns a number for the state, which the server's console
shows: 2 when the datapack is stopped, 1 while it is running, and 0 when it has ended. The other functions also `say`
what they did, which every player and the server's log see: `resume` at once, and `stop`, `kill` and `uninstall` when
the function they scheduled has done it. A text longer than the 256 characters `say` takes is said
as several lines, each cut at the last space within 256 characters, or at 256 where there is none. The texts name the
datapack by its namespace:
* `status`: `<namespace>: stopped by <what stopped it>, build <identifier>`, or `<namespace>: ended, build
  <identifier>`.
* `resume`: `<namespace>: resumed. Its load operation runs again at the next tick.`
* `stop`: `<namespace>: stopped. It stays stopped until "function <namespace>_admin:resume" runs.`, and `kill` the
  same with `killed`.
* `uninstall`: `<namespace>: uninstalled. Nothing of it is left in the world, and its files can be deleted.`


## Entire datapack end.

When the whole datapack ends (Main function exits), all created scoreboard objectives are removed,
all created NBT data is removed from the storage, all stopwatches are removed, the command queue is removed and cleared.
The datapack running boolean scoreboard is cleared at the very end.

## Macro arguments.

A macro function reads its macro arguments from the compound holding its NBT parameters (see
[function arguments](#function-arguments)): its frame on the stack, as in `function ... with storage <namespace>:main
Stack[-1]`, when a call can lead back to it, and its place in the main storage otherwise. A value its commands need as
text, such as a score, is copied there under its macro argument's name before the call.

The macro arguments themselves get names like scoreboard objectives (such as `C39Db`). To avoid issues, each function gets unique
names for their macro arguments, even if the macro argument compounds aren't shared. This means that if the name `a` is used
in a macro argument, no other function may use that name again.


## Scoreboard holders.

Unless explicitly provided by the code or the spec say so, scoreboards are only set for datapack's central fake player,
meaning regular entities do not get scores. Almost all operations are done on fake player scores.



## Registers.
The compiler during compilations tracks 2 sets of registers: scoreboard registers and NBT registers.

The registers are temporary scoreboards or NBT paths which can be used for one-off operations so that
new scoreboards or NBT doesn't have to be created at each operation. They MUST be assumed to be volatile,
so it cannot be assumed that the register values will persis after a function call inside a different function.
They are essentially only used between function calls.

NBT registers may have any type for their value, and they sit under the `Registers` tag of the main storage.

The number of registers is not limited, instead they are requested similarly to names, so the count can be dynamic.



## Constants.

Scoreboard constants are placed into generated-name scoreboards and set at load time, just like other scoreboards.
The compiler keeps track of all already set constants, so that when a constant is needed, it can fetch an existing
scoreboard name for that constant, or create a new one if it doesn't exist.


## Entity, player and block data queries.

Fetching entity (**especially** player) NBT and block NBT is very expensive, because the whole object has
to be serialized, even if it's just to fetch or write one property.

To avoid multiple fetches, the data is cached (per tick). When the first query is about to happen, the object's NBT
is copied over to an NBT register. Then, the NBT is copied over to an entry in the main storage's `NBTCache` tag.
The entry itself gets the key which is the object's identifier: UUID for entities by literally combining the 4 integers into a string,
and the block pos in the format `"x y z"` for blocks.


The cache stays valid for the entire tick unless there is an action which invalidates the cache.

**All cache is removed at the end of the tick.**

**Block cache invalidation simply means removing the cache entry entirely.**
For ALL blocks, cache is invalidated by:
* Any `setblock`, `clone` or `fill` commands being ran.
* `data` commands which mutate blocks are ran.


**For entities, their data cache is per-part.**
When attempting to access an entity's data, the first attempt is made at their cache. For example, an entity's `Health` tag.
If that tag doesn't exist, their entire data is recached. Then a second attempt is made. If the tag still doesn't exist, that
just means that this data didn't exist for the entity.

When invalidating cache, instead of removing the entire NBT tree, only that part of the
cache which needs invalidation is removed. This enables the cache to be remade only if a part which has been
invalidated is accessed, instead of always deleting all cache on every event.

The following list needs to be complete, and it needs checking what can be detected and what can't:
For an entity, its cache is invalidated if 
* `Health` and `AbsorptionAmount`: The `damage` command is ran with that entity as the target.
* `Pos` and `Rotation`: The `tp` or `teleport` command is ran with that entity as the target.
* `Motion`: The `tp` or `teleport` command is ran with the target location being an entity 
and the teleported entity being this entity.
* `active_effects`: The `effect` command is ran targeting this entity.
* `attributes`: The `attribute` command is ran targeting this entity. Item attribute modifiers
shouldn't affect this,. because those come a tick late, though this needs more testing.
* `Passengers`: The `ride` command is ran targeting this entity in some way.
* `Inventory`: The `item` command or `clear` command is ran targeting this entity.


## Objects.
Objects in code are handles as NBT objects. In the main storage's `Objects` tag, which is a compound,
each object is assigned an [object key](/spec/naming.md#object-names-in-code). The object key starts at 1
and continues going up for the 128-bit (technically 124-bit) number. A name can easily be generated with
a macro. Each object is an NBT compound in the `Objects` tag. In the compound, they store whatever data is needed.

Primitives such as integers, floats, decimals, strings and booleans simply store their value in the `Value` tag.
Complex classes use their member's names for their objects, and primitives are stored directly as values in them.

For example, a `Person` class that has the names `Age` and `Name` may be stored as
```NBT
{
    "Age": 37,
    "Name": "Ben"
}
```

Members of a class which are complex CLASS types and not primitives store references to the object key of that object.
That means that if this `Person` class were to have an `Address` member, and the address was of type `HomeAddress`,
then a separate object would be created for the `Address` member, and the `Person` class would contain a reference to
that object. The way it is done is by having the value b a compound, and in that compound have the key `#ref` be
the object ID.

So in this case:
```NBT
{
    "Age": 37,
    "Name": "Ben",
    "Address": {
        "#ref": "0039678"
    }
}
```

Then, in the main `Objects` compound:
```NBT
"0039678": {
    "Street": "Amogus",
    "HouseNumber": "60"
}
```

Structs are different in the fact that they are stored by value, not by reference, so the full object values
are embedded into the tag's value. Structs are also passed by value, just as in C#.



## Function arguments.
Arguments of the kinds kept in scores are passed in scores, as [control flow](/spec/control_flow.md#function-calls)
describes. A `long`, a `ulong` and a `decimal` are each two ints, and so two scores.

Values which scores cannot hold, such as strings, floats, structs, text components and references to objects, are kept
in NBT, and are never made into objects to be passed. A function which no call can lead back to keeps its NBT
parameters and local variables at a place of its own in the main storage, under a generated name. A function which a
call can lead back to keeps them in its own frame on the [stack](/spec/control_flow.md#recursion): the caller pushes
the frame with the arguments in it, and the frame is removed when the call returns, so these values need no saving
around calls. Each argument is copied in with `data modify ... set from`: a struct whole, since it is passed by value,
and an object as its reference.

A result which is not one score, such as a string or a `long`, is given back in a [register](#registers), which the
caller copies right after the call.