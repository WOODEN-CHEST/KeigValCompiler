# Void dimension.

Some library functions need information that the game only gives as the text output of a command, such as the IDs
of the enabled datapacks, which only `/datapack list` shows. The one place where commands can read such output is the
`LastOutput` of a command block. A command block runs its command only during the block ticks of its dimension, which
come after all `#minecraft:tick` functions, so no function can get the output while it runs. These library functions
therefore make requests, and each request is answered in a later tick.

The command blocks are placed in a dimension that the datapack adds for this purpose alone, so that they never
disturb the players. The dimension and everything else described here are only generated when the code uses a
library function that needs them.


## The dimension.

The datapack defines a dimension type and a dimension. Both get [generated names](/spec/naming.md) from the
project's namespace. This means that each datapack should (in theory) have a different dimension, so that multiple
datapacks made by this compiler can run together without bothering each others.

```JSON
// data/<namespace>/dimension_type/<name>.json
{
    "has_skylight": false,
    "has_ceiling": false,
    "has_ender_dragon_fight": false,
    "coordinate_scale": 1.0,
    "min_y": 0,
    "height": 256,
    "logical_height": 256,
    "infiniburn": "#minecraft:infiniburn_overworld",
    "ambient_light": 0.0,
    "monster_spawn_light_level": 0,
    "monster_spawn_block_light_limit": 0
}
```

```JSON
// data/<namespace>/dimension/<name>.json
{
    "type": "<namespace>:<name of the dimension type>",
    "generator": {
        "type": "minecraft:flat",
        "settings": {
            "biome": "minecraft:the_void",
            "layers": [],
            "features": false,
            "lakes": false,
            "structure_overrides": []
        }
    }
}
```

The dimension is empty. `features` has to stay `false`, because the void biome's only feature is a stone platform
that covers chunk 0 0, where the command blocks go. Without sky light, placing and removing blocks causes little
lighting work. The height of 256 is explained under [Limits](#limits).

A dimension of the datapack's own has two consequences for the people who use the datapack:

* The game creates a datapack's dimensions only when it loads the world. If the datapack is added to a running world
  and the world is only reloaded, the dimension does not exist until the world is restarted. Until then, every
  request throws an internal exception.
* A singleplayer world with a dimension other than the three vanilla ones counts as using experimental settings.
  Every time such a world is opened, the game first shows a screen warning that experimental worlds are not
  supported, and offers to make a backup before loading. Servers show no warning.


## The chunk.

Everything happens in chunk 0 0 of the dimension. The chunk is force-loaded when the datapack loads, and the
force-load is removed when the datapack [finishes running](/spec/command-rules.md). Blocks are only placed in the
chunk once `execute if loaded` finds it loaded. Until then, requests keep waiting.

The chunk's 65,536 positions are numbered from 0, along X first, then along Z, then upwards:

```
x = p % 16
z = (p / 16) % 16
y = p / 256
```


## Requests.

A request asks for the output of one command. Requests are made by library functions. A request holds the command,
and whatever the library function needs to find the result again.

Requests wait in a queue. At the end of the tick operation's execute function (see [runtime](/spec/runtime.md)),
the waiting requests are placed in the chunk as one batch:

* position 0 gets the header, a command block that runs a runtime function;
* positions 1 to n get one command block for each of the batch's n requests, in the order the requests were made,
  each running its request's command;
* position n + 1 gets the finisher, a command block that runs another runtime function.

A tick with no waiting requests places nothing.

All of these are impulse command blocks. They are placed with `setblock ... strict`, so that no neighbours are
updated, and with `auto:1b`, which makes each of them run once during the block ticks of the same tick. The command
of a request's block is copied from storage with `data modify block`, so it never has to be escaped into NBT. The
request blocks have `TrackOutput:1b`. The header and the finisher have `TrackOutput:0b`, so their own output goes
nowhere.

Block ticks that are due in the same tick run in the order they were scheduled. The header therefore runs first,
then the requests in order, then the finisher. All of this happens in the same tick as the placement, after the tick
functions.

At the start of the next tick operation's execute function, the batch is collected. For each request, in order, its
block's `LastOutput` and `SuccessCount` become the request's result. Then all of the batch's blocks are removed with
`setblock ... air strict`. A request made during the load or tick operation therefore gets its result in the next
tick. A request made at any other time waits for the next placement, and gets its result a tick later.

`LastOutput` is the last message the command sent, as a text component behind a timestamp:
`{text:"[HH:mm:ss] ",extra:[<message>]}`. It is missing when the command sent no message. `SuccessCount` is how many
times the command succeeded.


## Game rules.

* `command_blocks_work` must be `true`, or command blocks run nothing. The datapack never changes it. While it is
  `false`, every request throws an internal exception.
* `send_command_feedback` must be `true` while the request blocks run, or the messages of commands that succeed are
  not kept. `command_block_output` must be `false`, or many of the requests' messages are also sent to operators
  and written to the server log.
  The header saves both rules in storage and sets them. The finisher restores them, and marks the batch as run.
  Only the batch's own blocks run between the two, so players, other command blocks and other datapacks never see
  the changed values.

If the batch didn't run because the chunk wasn't loaded, it causes no error and simply waits
for the next opportunity.
A batch can be collected without having been marked as run, when `command_blocks_work` was set to `false` after the
batch was placed. If it wasn't run because of this, the batch fails with an internal exception, 
and the game rules are restored if the header saved them.


## Limits.

A batch holds at most 65,534 requests. Together with the header and the finisher, they fill the chunk exactly. A
request made while 65,534 requests are already waiting throws an internal exception.

The game runs at most 65,536 scheduled block ticks per dimension in one tick, and leaves the rest for later ticks. A
taller chunk would therefore not let more requests run in one tick.


## Commands in requests.

A request's command runs as the command block: at its position in this dimension, with permission level 2, and under
the name `@`. A library function that needs another position, dimension or executor puts `execute ... run` in front
of its command. The output still goes to the command block.

Only the last message a command sends is kept, so a command that sends several messages has to be split:
`datapack list enabled` and `datapack list available` instead of `datapack list`. Commands run by `/function` send
no messages, so the request's command has to be the command itself, not a function that contains it.


## Load and cleanup.

When the datapack loads, it first restores the game rules if a header saved them and no finisher restored them. It
then checks that the dimension exists, force-loads the chunk, and removes the blocks of a batch that was placed but
not collected, such as one placed in the tick before a `/reload`. Requests and results from before the load are
dropped.

When the datapack finishes running, it removes the force-load. The dimension stays for as long as the datapack is
enabled, but its chunk is left empty.
