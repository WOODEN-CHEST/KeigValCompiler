schedule clear longloop_main:0
schedule clear longloop_main:3
schedule clear longloop_main:4
schedule clear longloop_main:5
schedule clear longloop_main:a
schedule clear longloop_main:b
schedule clear longloop_main:c
execute unless data storage longloop:main SavedMaxSequenceLength store result storage longloop:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.longloop_3 dummy
execute store result score #kgvl kgvl.longloop_3 run gamerule max_command_sequence_length
execute if score #kgvl kgvl.longloop_3 matches ..11 run gamerule max_command_sequence_length 12
scoreboard objectives remove kgvl.longloop_3
