execute if data storage longloop:main {Stopped:"b3e5578d63199367"} run return 0
data remove storage longloop:main Stopped
data remove storage longloop:main StoppedBy
execute unless data storage longloop:main SavedMaxSequenceLength store result storage longloop:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.longloop_0
scoreboard objectives add kgvl.longloop_0 dummy
scoreboard players set #kgvl kgvl.longloop_0 0
