execute if data storage fibonacci:main {Stopped:"963110a297b54bf8"} run return 0
data remove storage fibonacci:main Stopped
data remove storage fibonacci:main StoppedBy
execute unless data storage fibonacci:main SavedMaxSequenceLength store result storage fibonacci:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.fibonacci_0
scoreboard objectives add kgvl.fibonacci_0 dummy
scoreboard players set #kgvl kgvl.fibonacci_0 0
