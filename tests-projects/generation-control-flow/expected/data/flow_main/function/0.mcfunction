execute if data storage flow:main {Stopped:"532efd9cbad647db"} run return 0
data remove storage flow:main Stopped
data remove storage flow:main StoppedBy
execute unless data storage flow:main SavedMaxSequenceLength store result storage flow:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.flow_0
scoreboard objectives add kgvl.flow_0 dummy
scoreboard players set #kgvl kgvl.flow_0 0
