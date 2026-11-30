# Datapack runtime.

This describes how the compiled datapack behaves at runtime.



## Datapack structure.

The generated datapack's directory gets a `pack.mcmeta` file which contains meta data about the datapack.
It always defines the min and max formats of the datapack as the ones the compiler targets.

Then, in the `data` directory, there are 2+ directories: the `minecraft` data directory, and the
`{project_namespace}_main` directory which is the main module of the generated packs.

Any additional modules may be added if needed.

The generated pack omits all data and functionality which the user code does not use. That means that, for example, if the
user does not use any math functions in their code, the datapack will contain no math function implementations, even if they
are in the standard library.


## Load and tick.

The datapacks' first entry point is the functions called in the load tag.
The function called by load is the source code's `Main` function, not the tick one. To have a ticking datapack,
the user must subscribe to the server's tick event.

The main function can be placed in any class. It has to be called `Main`, 
be static and has a single parameter of type `DatapackEntryArgs`.
The `DatapackEntryArgs` contains arguments for that specific datapack.
Which class contains the `Main` function is specified by the [project's config](/spec/kglv-project-json.md).


The datapack initially defines 3 functions each in the load and tick tag of the `minecraft` namespace, not replacing existing ones.

For both load and tick, the 3 functions are like start, execute and stop functions. The first one begins the operation,
the second one executes it, and third one ends it.

### Operation start.
At the start of the operation, the goal is to ensure that the `max_command_sequence_length` gamerule allows executing all commands
in the datapack without issue. 

There are 2 problems here to solve when ensuring this:
1: Changing the max sequence length during a function does not change that call stack's max sequence length.
2: The users of the world may want to have their own sequence lengths. They are global, so this datapack changing
it could affect other unrelated functionality in the world.

**The fix to the 2nd issue is storing the sequence length at the start of the operation and restore it at the end.**
The current sequence length is queried and stored in the main NBT storage's `SavedMaxSequenceLength` int property.
Using a macro, the score value is restored in the end function, and storage data deleted.

**The fix to the 1st issue is to split the sequence length storing and updating into separate call stacks.**
The split is done in the load and tick tags, as Minecraft creates a new call stack for each called function in a tag.


### Operation end.

The sequence length is read again, and, using a macro, the sequence length is restored to the read value.


### Main load function.

The main load function creates all scoreboards, NBT data and other things needed by the datapack to exist.
It then executes the `Main` function.s

## Macro arguments.

Macro arguments for a function call are kept under the main storage's `MacroArgs` tag.
Under this tag, there are the `Const`, `Dynamic` and `DynamicObjectNumber` tags. Under the const and dynamic tags,
there are [object name](/spec/naming.md) keyed compounds, each being a compound which contains the macro arguments for a function call.

The `DynamicObjectNumber` is an [object number](/spec/naming.md). It's the object name for the dynamic object keys.

The difference is that the `Const` compound stored arguments for call sites without any detected recursion. This allows to save
performance by hardcoding the argument path and not generating it. Functions which have recursion detected, or cannot be assured
to not be recursive, use the `Dynamic` compound, which gets a argument number for each function call.

Both constant and dynamic arg compounds for each function call are removed with the `data remove` command once the function has ended.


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