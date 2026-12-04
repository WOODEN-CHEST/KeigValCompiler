execute if data storage bound:main {Stopped:"73595bea18bb31fe"} run return 0
data remove storage bound:main Stopped
data remove storage bound:main StoppedBy
execute unless data storage bound:main SavedMaxSequenceLength store result storage bound:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 256
scoreboard objectives remove kgvl.bound_0
scoreboard objectives add kgvl.bound_0 dummy
scoreboard players set #kgvl kgvl.bound_0 0
