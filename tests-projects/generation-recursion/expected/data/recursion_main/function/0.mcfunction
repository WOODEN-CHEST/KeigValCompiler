execute if data storage recursion:main {Stopped:"60cd5fd8114da4ba"} run return 0
data remove storage recursion:main Stopped
data remove storage recursion:main StoppedBy
execute unless data storage recursion:main SavedMaxSequenceLength store result storage recursion:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.recursion_0
scoreboard objectives add kgvl.recursion_0 dummy
scoreboard players set #kgvl kgvl.recursion_0 0
