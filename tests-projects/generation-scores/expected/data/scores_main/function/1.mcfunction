scoreboard players set #kgvl kgvl.scores_0 5
scoreboard players set #kgvl kgvl.scores_1 -3
scoreboard players operation #kgvl kgvl.scores_2 = #kgvl kgvl.scores_0
scoreboard players operation #kgvl kgvl.scores_2 += #kgvl kgvl.scores_1
scoreboard players add #kgvl kgvl.scores_2 7
scoreboard players remove #kgvl kgvl.scores_2 2
scoreboard players remove #kgvl kgvl.scores_2 4
scoreboard players operation #kgvl kgvl.scores_2 *= #kgvl kgvl.scores_3
scoreboard players add #kgvl kgvl.scores_2 10
scoreboard players add #kgvl kgvl.scores_2 1
scoreboard players operation #kgvl kgvl.scores_2 -= #kgvl kgvl.scores_0
scoreboard players operation #kgvl kgvl.scores_4 = #kgvl kgvl.scores_0
scoreboard players operation #kgvl kgvl.scores_4 -= #kgvl kgvl.scores_2
scoreboard players operation #kgvl kgvl.scores_2 = #kgvl kgvl.scores_4
scoreboard players operation #kgvl kgvl.scores_5 = #kgvl kgvl.scores_0
scoreboard players operation #kgvl kgvl.scores_5 *= #kgvl kgvl.scores_1
scoreboard players operation #kgvl kgvl.scores_4 = #kgvl kgvl.scores_2
scoreboard players operation #kgvl kgvl.scores_4 *= #kgvl kgvl.scores_0
scoreboard players operation #kgvl kgvl.scores_5 += #kgvl kgvl.scores_4
scoreboard players set #kgvl kgvl.scores_6 0
scoreboard players operation #kgvl kgvl.scores_6 -= #kgvl kgvl.scores_0
scoreboard players operation #kgvl kgvl.scores_6 *= #kgvl kgvl.scores_7
scoreboard players set #kgvl kgvl.scores_8 65
scoreboard players operation #kgvl kgvl.scores_8 += #kgvl kgvl.scores_0
scoreboard players set #kgvl kgvl.scores_1 10
scoreboard players set #kgvl kgvl.scores_0 10
scoreboard players operation #kgvl kgvl.scores_9 = #kgvl kgvl.scores_0
scoreboard players add #kgvl kgvl.scores_0 1
scoreboard players add #kgvl kgvl.scores_0 1
scoreboard players operation #kgvl kgvl.scores_a = #kgvl kgvl.scores_0
scoreboard players remove #kgvl kgvl.scores_0 1
scoreboard players remove #kgvl kgvl.scores_1 1
scoreboard players operation #kgvl kgvl.scores_b = #kgvl kgvl.scores_0
scoreboard players set #kgvl kgvl.scores_0 2
scoreboard players add #kgvl kgvl.scores_b 2
scoreboard players set #kgvl kgvl.scores_c 2147483647
scoreboard players add #kgvl kgvl.scores_c 1
execute store success score #kgvl kgvl.scores_d if score #kgvl kgvl.scores_0 < #kgvl kgvl.scores_1
execute store success score #kgvl kgvl.scores_e if score #kgvl kgvl.scores_0 matches ..10
execute store success score #kgvl kgvl.scores_f if score #kgvl kgvl.scores_0 matches ..4
execute store success score #kgvl kgvl.scores_g if score #kgvl kgvl.scores_0 = #kgvl kgvl.scores_1
execute store success score #kgvl kgvl.scores_h unless score #kgvl kgvl.scores_0 matches 3
scoreboard players set #kgvl kgvl.scores_i 0
execute store success score #kgvl kgvl.scores_j unless score #kgvl kgvl.scores_d matches 1
scoreboard players set #kgvl kgvl.scores_k 0
execute if score #kgvl kgvl.scores_d matches 1 if score #kgvl kgvl.scores_e matches 1 run scoreboard players set #kgvl kgvl.scores_k 1
scoreboard players set #kgvl kgvl.scores_l 0
execute if score #kgvl kgvl.scores_d matches 1 run scoreboard players set #kgvl kgvl.scores_l 1
execute if score #kgvl kgvl.scores_e matches 1 run scoreboard players set #kgvl kgvl.scores_l 1
scoreboard players set #kgvl kgvl.scores_m 0
execute if score #kgvl kgvl.scores_d matches 1 if score #kgvl kgvl.scores_e matches 1 run scoreboard players set #kgvl kgvl.scores_m 1
execute unless score #kgvl kgvl.scores_f = #kgvl kgvl.scores_g run scoreboard players set #kgvl kgvl.scores_m 1
execute store success score #kgvl kgvl.scores_n if score #kgvl kgvl.scores_d = #kgvl kgvl.scores_e
execute store success score #kgvl kgvl.scores_d unless score #kgvl kgvl.scores_d matches 1
scoreboard players set #kgvl kgvl.scores_4 0
execute if score #kgvl kgvl.scores_d matches 1 if score #kgvl kgvl.scores_e matches 1 run scoreboard players set #kgvl kgvl.scores_4 1
scoreboard players operation #kgvl kgvl.scores_d = #kgvl kgvl.scores_4
scoreboard players set #kgvl kgvl.scores_4 0
execute if score #kgvl kgvl.scores_e matches 1 if score #kgvl kgvl.scores_f matches 1 run scoreboard players set #kgvl kgvl.scores_4 1
scoreboard players operation #kgvl kgvl.scores_e = #kgvl kgvl.scores_4
scoreboard players operation #kgvl kgvl.scores_o = #kgvl kgvl.scores_2
scoreboard players operation #kgvl kgvl.scores_o *= #kgvl kgvl.scores_2
scoreboard players operation #kgvl kgvl.scores_2 = #kgvl kgvl.scores_o
tellraw @a "Done"
