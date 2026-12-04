execute if data storage cleanup:main {Stopped:"1f00adb4026c3218"} run return 0
data remove storage cleanup:main Stopped
data remove storage cleanup:main StoppedBy
execute unless data storage cleanup:main SavedMaxSequenceLength store result storage cleanup:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 256
scoreboard objectives remove kgvl.cleanup_0
scoreboard objectives add kgvl.cleanup_0 dummy
scoreboard players set #kgvl kgvl.cleanup_0 0
