execute if data storage fibonacci:main {Stopped:"b92d174970e5c5c9"} run return 0
data remove storage fibonacci:main Stopped
data remove storage fibonacci:main StoppedBy
execute unless data storage fibonacci:main SavedMaxSequenceLength store result storage fibonacci:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.fibonacci_0
scoreboard objectives add kgvl.fibonacci_0 dummy
scoreboard objectives remove kgvl.fibonacci_1
scoreboard objectives add kgvl.fibonacci_1 dummy
scoreboard objectives remove kgvl.fibonacci_2
scoreboard objectives add kgvl.fibonacci_2 dummy
scoreboard objectives remove kgvl.fibonacci_3
scoreboard objectives add kgvl.fibonacci_3 dummy
scoreboard objectives remove kgvl.fibonacci_4
scoreboard objectives add kgvl.fibonacci_4 dummy
scoreboard objectives remove kgvl.fibonacci_5
scoreboard objectives add kgvl.fibonacci_5 dummy
scoreboard objectives remove kgvl.fibonacci_6
scoreboard objectives add kgvl.fibonacci_6 dummy
scoreboard objectives remove kgvl.fibonacci_7
scoreboard objectives add kgvl.fibonacci_7 dummy
scoreboard objectives remove kgvl.fibonacci_8
scoreboard objectives add kgvl.fibonacci_8 dummy
scoreboard objectives remove kgvl.fibonacci_9
scoreboard objectives add kgvl.fibonacci_9 dummy
scoreboard objectives remove kgvl.fibonacci_a
scoreboard objectives add kgvl.fibonacci_a dummy
scoreboard objectives remove kgvl.fibonacci_b
scoreboard objectives add kgvl.fibonacci_b dummy
data modify storage fibonacci:main Stack set value []
scoreboard players set #kgvl kgvl.fibonacci_b 0
