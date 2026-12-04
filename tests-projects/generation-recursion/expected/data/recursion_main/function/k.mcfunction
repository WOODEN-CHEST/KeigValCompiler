schedule clear recursion_main:0
schedule clear recursion_main:e
schedule clear recursion_main:f
schedule clear recursion_main:g
schedule clear recursion_main:l
schedule clear recursion_main:m
schedule clear recursion_main:n
execute unless data storage recursion:main SavedMaxSequenceLength store result storage recursion:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.recursion_B dummy
execute store result score #kgvl kgvl.recursion_B run gamerule max_command_sequence_length
execute if score #kgvl kgvl.recursion_B matches ..46 run gamerule max_command_sequence_length 47
scoreboard objectives remove kgvl.recursion_B
