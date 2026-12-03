execute if data storage longloop:main {Stopped:"16aeebac2fbbbe6b"} run return 0
data remove storage longloop:main Stopped
data remove storage longloop:main StoppedBy
execute unless data storage longloop:main SavedMaxSequenceLength store result storage longloop:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.longloop_0
scoreboard objectives add kgvl.longloop_0 dummy
scoreboard objectives remove kgvl.longloop_1
scoreboard objectives add kgvl.longloop_1 dummy
scoreboard objectives remove kgvl.longloop_2
scoreboard objectives add kgvl.longloop_2 dummy
scoreboard players set #kgvl kgvl.longloop_2 0
