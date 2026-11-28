# Command rules.

These are various rules to follow while implementing command compilation.


## Datapack data is temporary.

The scoreboards, storage data and other runtime data which is temporary in a typical program should
also be temporary in the compiled datapacks. All created scoreboards and storage NBT data should be removed
once the datapack finishes running. The datapack should do a cleanup of as much of its content as possible.

If the creator wants to have permanent scoreboards or tags, they can use the library's API to created named
scoreboards, tags, NBT data or anything else, which they can then reference in their code.



## Scoreboard tags.

Scoreboard tags added onto an entity via the `/tag` command should be avoided.

The reason is that scoreboard tags can only be modified on entities which currently exist in the world, but
the tags themselves persist even for offline or unloaded entities. Because of this, it is not guaranteed that
all tags which the datapack added can be later removed during cleanup.