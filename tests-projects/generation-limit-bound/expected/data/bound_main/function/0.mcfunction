execute if data storage bound:main {Stopped:"40805c74c42c5aea"} run return 0
data remove storage bound:main Stopped
data remove storage bound:main StoppedBy
execute unless data storage bound:main SavedMaxSequenceLength store result storage bound:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 40
scoreboard objectives remove kgvl.bound_0
scoreboard objectives add kgvl.bound_0 dummy
scoreboard objectives remove kgvl.bound_1
scoreboard objectives add kgvl.bound_1 dummy
scoreboard objectives remove kgvl.bound_2
scoreboard objectives add kgvl.bound_2 dummy
scoreboard objectives remove kgvl.bound_3
scoreboard objectives add kgvl.bound_3 dummy
scoreboard objectives remove kgvl.bound_4
scoreboard objectives add kgvl.bound_4 dummy
scoreboard objectives remove kgvl.bound_5
scoreboard objectives add kgvl.bound_5 dummy
scoreboard players set #kgvl kgvl.bound_5 0
