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

The main function can be placed in any class. It has to be called `Main`, be static and has a single parameter of type
`DatapackEntryArgs`. The `DatapackEntryArgs` will contain arguments for that specific datapack. Right now that class is empty.s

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


### Main load function.

The main load function creates all scoreboards, NBT data and other things needed by the datapack to exist.
It then executes the



## Macro arguments.

Macro arguments for a function call are kept under the main storage's `MacroArgs` tag.
Under this tag, there are the `Const`, `Dynamic` and `DynamicObjectNumber` tags. Under the const and dynamic tags,
there are [object name](/spec/naming.md) keyed compounds, each being a compound which contains the macro arguments for a function call.

The `DynamicObjectNumber` is an [object number](/spec/naming.md). It's the object name for the dynamic object keys.

The difference is that the `Const` compound stored arguments for call sites without any detected recursion. This allows to save
performance by hardcoding the argument path and not generating it. Functions which have recursion detected, or cannot be assured
to not be recursive, use the `Dynamic` compound, which gets a argument number for each function call.

Both constant and dynamic arg compounds for each function call are removed with the `data remove` command once the function has ended.


## Registers.

