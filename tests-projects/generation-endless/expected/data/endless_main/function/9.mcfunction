schedule clear endless_main:0
schedule clear endless_main:3
schedule clear endless_main:4
schedule clear endless_main:5
schedule clear endless_main:a
schedule clear endless_main:b
schedule clear endless_main:c
execute unless data storage endless:main SavedMaxSequenceLength store result storage endless:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.endless_2 dummy
execute store result score #kgvl kgvl.endless_2 run gamerule max_command_sequence_length
execute if score #kgvl kgvl.endless_2 matches ..10 run gamerule max_command_sequence_length 11
scoreboard objectives remove kgvl.endless_2
