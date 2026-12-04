schedule clear messages_main:0
schedule clear messages_main:9
schedule clear messages_main:a
schedule clear messages_main:b
schedule clear messages_main:g
schedule clear messages_main:h
schedule clear messages_main:i
execute unless data storage messages:main SavedMaxSequenceLength store result storage messages:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.messages_u dummy
execute store result score #kgvl kgvl.messages_u run gamerule max_command_sequence_length
execute if score #kgvl kgvl.messages_u matches ..40 run gamerule max_command_sequence_length 41
scoreboard objectives remove kgvl.messages_u
