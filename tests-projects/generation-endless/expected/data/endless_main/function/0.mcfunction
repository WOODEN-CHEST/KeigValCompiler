execute if data storage endless:main {Stopped:"250223fcffdb60a4"} run return 0
data remove storage endless:main Stopped
data remove storage endless:main StoppedBy
execute unless data storage endless:main SavedMaxSequenceLength store result storage endless:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 1000
scoreboard objectives remove kgvl.endless_0
scoreboard objectives add kgvl.endless_0 dummy
scoreboard players set #kgvl kgvl.endless_0 0
