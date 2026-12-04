schedule clear cleanup_main:0
schedule clear cleanup_main:3
schedule clear cleanup_main:4
schedule clear cleanup_main:5
schedule clear cleanup_main:a
schedule clear cleanup_main:b
schedule clear cleanup_main:c
execute unless data storage cleanup:main SavedMaxSequenceLength store result storage cleanup:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.cleanup_5b dummy
execute store result score #kgvl kgvl.cleanup_5b run gamerule max_command_sequence_length
execute if score #kgvl kgvl.cleanup_5b matches ..329 run gamerule max_command_sequence_length 330
scoreboard objectives remove kgvl.cleanup_5b
