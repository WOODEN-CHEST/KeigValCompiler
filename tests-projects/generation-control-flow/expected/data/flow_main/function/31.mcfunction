schedule clear flow_main:0
schedule clear flow_main:2v
schedule clear flow_main:2w
schedule clear flow_main:2x
schedule clear flow_main:32
schedule clear flow_main:33
schedule clear flow_main:34
execute unless data storage flow:main SavedMaxSequenceLength store result storage flow:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.flow_2i dummy
execute store result score #kgvl kgvl.flow_2i run gamerule max_command_sequence_length
execute if score #kgvl kgvl.flow_2i matches ..151 run gamerule max_command_sequence_length 152
scoreboard objectives remove kgvl.flow_2i
