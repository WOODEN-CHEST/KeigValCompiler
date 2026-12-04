execute if data storage messages:main {Stopped:"5d5d43c11ccfe362"} run return 0
data remove storage messages:main Stopped
data remove storage messages:main StoppedBy
execute unless data storage messages:main SavedMaxSequenceLength store result storage messages:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.messages_0
scoreboard objectives add kgvl.messages_0 dummy
scoreboard players set #kgvl kgvl.messages_0 0
