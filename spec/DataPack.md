# DataPack

How datapack metainfo is handled in the compiled datapacks.


## Properties.

The `DataPack` class provides many some properties to query, and the `MinecraftServer` class also provides methods
to query all datapacks or specific datapacks by name or state (enabled / disabled).


## Listing datapacks.

The `datapack list` command returns a text component containing the file names of all the datapacks.
It shows 2 messages: the enabled packs, then the available packs.
The names are extracted from command block output, thus this is a delayed task.

Since there are 2 messages and only one output text component, the extraction needs to be done once
per datapack status, so one command block runs `datapack list enabled` and one `datapack list available`.

Once these commands are ran, the output is processed and results are placed into the main storage's
`DataPack.List` array. In this array, each datapack gets one compound. The compound's entries are

```NBT
"IsEnabled": 0b | 1b, // 0b for disabled datapacks, 1b for enabled ones.
"FileName": "file/MyPack" // The filename of the pack.
```

This datapack list is cached and used without rerunning the command blocks. The cache is invalidated
when a datapack reload happens. This means that the first access to, for example, the `GetDataPacks(DataPackState state)`
method has a 1-tick delay, next accesses are instant.