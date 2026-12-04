schedule clear bound_main:0
schedule clear bound_main:3
schedule clear bound_main:4
schedule clear bound_main:5
schedule clear bound_main:a
schedule clear bound_main:b
schedule clear bound_main:c
execute unless data storage bound:main SavedMaxSequenceLength store result storage bound:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.bound_b dummy
execute store result score #kgvl kgvl.bound_b run gamerule max_command_sequence_length
execute if score #kgvl kgvl.bound_b matches ..19 run gamerule max_command_sequence_length 20
scoreboard objectives remove kgvl.bound_b
