scoreboard players operation #kgvl kgvl.calls_K = #kgvl kgvl.calls_4
execute store result score #kgvl kgvl.calls_L run function calls_main:d
scoreboard players operation #kgvl kgvl.calls_K = #kgvl kgvl.calls_3
execute store result score #kgvl kgvl.calls_M run function calls_main:d
scoreboard players operation #kgvl kgvl.calls_K = #kgvl kgvl.calls_4
execute store result score #kgvl kgvl.calls_N run function calls_main:d
scoreboard players set #kgvl kgvl.calls_O 0
execute if score #kgvl kgvl.calls_M matches 1 unless score #kgvl kgvl.calls_N matches 1 run scoreboard players set #kgvl kgvl.calls_O 1
scoreboard players operation #kgvl kgvl.calls_P = #kgvl kgvl.calls_L
execute store success score #kgvl kgvl.calls_Q if score #kgvl kgvl.calls_3 < #kgvl kgvl.calls_4
execute store result score #kgvl kgvl.calls_R run function calls_main:e
scoreboard players operation #kgvl kgvl.calls_K = #kgvl kgvl.calls_3
scoreboard players operation #kgvl kgvl.calls_K -= #kgvl kgvl.calls_4
execute store result score #kgvl kgvl.calls_M run function calls_main:d
scoreboard players operation #kgvl kgvl.calls_S = #kgvl kgvl.calls_M
execute store success score #kgvl kgvl.calls_M unless score #kgvl kgvl.calls_L = #kgvl kgvl.calls_O
execute store success score #kgvl kgvl.calls_N if score #kgvl kgvl.calls_M = #kgvl kgvl.calls_R
execute store success score #kgvl kgvl.calls_T unless score #kgvl kgvl.calls_N = #kgvl kgvl.calls_S
return run scoreboard players get #kgvl kgvl.calls_T
