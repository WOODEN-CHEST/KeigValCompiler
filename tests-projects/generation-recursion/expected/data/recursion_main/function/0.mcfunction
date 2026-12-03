execute if data storage recursion:main {Stopped:"3bfdacd5b4673c7c"} run return 0
data remove storage recursion:main Stopped
data remove storage recursion:main StoppedBy
execute unless data storage recursion:main SavedMaxSequenceLength store result storage recursion:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
gamerule max_command_sequence_length 33554432
scoreboard objectives remove kgvl.recursion_0
scoreboard objectives add kgvl.recursion_0 dummy
scoreboard objectives remove kgvl.recursion_1
scoreboard objectives add kgvl.recursion_1 dummy
scoreboard objectives remove kgvl.recursion_2
scoreboard objectives add kgvl.recursion_2 dummy
scoreboard objectives remove kgvl.recursion_3
scoreboard objectives add kgvl.recursion_3 dummy
scoreboard objectives remove kgvl.recursion_4
scoreboard objectives add kgvl.recursion_4 dummy
scoreboard objectives remove kgvl.recursion_5
scoreboard objectives add kgvl.recursion_5 dummy
scoreboard objectives remove kgvl.recursion_6
scoreboard objectives add kgvl.recursion_6 dummy
scoreboard objectives remove kgvl.recursion_7
scoreboard objectives add kgvl.recursion_7 dummy
scoreboard objectives remove kgvl.recursion_8
scoreboard objectives add kgvl.recursion_8 dummy
scoreboard objectives remove kgvl.recursion_9
scoreboard objectives add kgvl.recursion_9 dummy
scoreboard objectives remove kgvl.recursion_a
scoreboard objectives add kgvl.recursion_a dummy
scoreboard objectives remove kgvl.recursion_b
scoreboard objectives add kgvl.recursion_b dummy
scoreboard objectives remove kgvl.recursion_c
scoreboard objectives add kgvl.recursion_c dummy
scoreboard objectives remove kgvl.recursion_d
scoreboard objectives add kgvl.recursion_d dummy
scoreboard objectives remove kgvl.recursion_e
scoreboard objectives add kgvl.recursion_e dummy
scoreboard objectives remove kgvl.recursion_f
scoreboard objectives add kgvl.recursion_f dummy
scoreboard objectives remove kgvl.recursion_g
scoreboard objectives add kgvl.recursion_g dummy
scoreboard objectives remove kgvl.recursion_h
scoreboard objectives add kgvl.recursion_h dummy
scoreboard objectives remove kgvl.recursion_i
scoreboard objectives add kgvl.recursion_i dummy
scoreboard objectives remove kgvl.recursion_j
scoreboard objectives add kgvl.recursion_j dummy
scoreboard objectives remove kgvl.recursion_k
scoreboard objectives add kgvl.recursion_k dummy
scoreboard objectives remove kgvl.recursion_l
scoreboard objectives add kgvl.recursion_l dummy
scoreboard objectives remove kgvl.recursion_m
scoreboard objectives add kgvl.recursion_m dummy
scoreboard objectives remove kgvl.recursion_n
scoreboard objectives add kgvl.recursion_n dummy
scoreboard objectives remove kgvl.recursion_o
scoreboard objectives add kgvl.recursion_o dummy
scoreboard objectives remove kgvl.recursion_p
scoreboard objectives add kgvl.recursion_p dummy
scoreboard objectives remove kgvl.recursion_q
scoreboard objectives add kgvl.recursion_q dummy
scoreboard objectives remove kgvl.recursion_r
scoreboard objectives add kgvl.recursion_r dummy
scoreboard objectives remove kgvl.recursion_s
scoreboard objectives add kgvl.recursion_s dummy
scoreboard objectives remove kgvl.recursion_t
scoreboard objectives add kgvl.recursion_t dummy
scoreboard objectives remove kgvl.recursion_u
scoreboard objectives add kgvl.recursion_u dummy
scoreboard objectives remove kgvl.recursion_v
scoreboard objectives add kgvl.recursion_v dummy
scoreboard objectives remove kgvl.recursion_w
scoreboard objectives add kgvl.recursion_w dummy
scoreboard objectives remove kgvl.recursion_x
scoreboard objectives add kgvl.recursion_x dummy
scoreboard objectives remove kgvl.recursion_y
scoreboard objectives add kgvl.recursion_y dummy
scoreboard objectives remove kgvl.recursion_z
scoreboard objectives add kgvl.recursion_z dummy
scoreboard objectives remove kgvl.recursion_A
scoreboard objectives add kgvl.recursion_A dummy
scoreboard players set #kgvl kgvl.recursion_m 2
data modify storage recursion:main Stack set value []
scoreboard players set #kgvl kgvl.recursion_A 0
