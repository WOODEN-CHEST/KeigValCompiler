execute if data storage messages:main {Stopped:"452c8d14c460bf93"} run return 0
data remove storage messages:main Stopped
data remove storage messages:main StoppedBy
execute unless data storage messages:main SavedMaxSequenceLength store result storage messages:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.messages_0
scoreboard objectives add kgvl.messages_0 dummy
scoreboard objectives remove kgvl.messages_1
scoreboard objectives add kgvl.messages_1 dummy
scoreboard objectives remove kgvl.messages_2
scoreboard objectives add kgvl.messages_2 dummy
scoreboard objectives remove kgvl.messages_3
scoreboard objectives add kgvl.messages_3 dummy
scoreboard objectives remove kgvl.messages_4
scoreboard objectives add kgvl.messages_4 dummy
scoreboard objectives remove kgvl.messages_5
scoreboard objectives add kgvl.messages_5 dummy
scoreboard objectives remove kgvl.messages_6
scoreboard objectives add kgvl.messages_6 dummy
scoreboard objectives remove kgvl.messages_7
scoreboard objectives add kgvl.messages_7 dummy
scoreboard objectives remove kgvl.messages_8
scoreboard objectives add kgvl.messages_8 dummy
scoreboard objectives remove kgvl.messages_9
scoreboard objectives add kgvl.messages_9 dummy
scoreboard objectives remove kgvl.messages_a
scoreboard objectives add kgvl.messages_a dummy
scoreboard objectives remove kgvl.messages_b
scoreboard objectives add kgvl.messages_b dummy
scoreboard objectives remove kgvl.messages_c
scoreboard objectives add kgvl.messages_c dummy
scoreboard objectives remove kgvl.messages_d
scoreboard objectives add kgvl.messages_d dummy
scoreboard objectives remove kgvl.messages_e
scoreboard objectives add kgvl.messages_e dummy
scoreboard objectives remove kgvl.messages_f
scoreboard objectives add kgvl.messages_f dummy
scoreboard objectives remove kgvl.messages_g
scoreboard objectives add kgvl.messages_g dummy
scoreboard objectives remove kgvl.messages_h
scoreboard objectives add kgvl.messages_h dummy
scoreboard objectives remove kgvl.messages_i
scoreboard objectives add kgvl.messages_i dummy
scoreboard players set #kgvl kgvl.messages_e 2
data modify storage messages:main Stack set value []
scoreboard players set #kgvl kgvl.messages_i 0
