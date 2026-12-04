data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_t
scoreboard players remove #kgvl kgvl.flow_t 1
execute store result score #kgvl kgvl.flow_1K run function flow_main:1z
execute store result score #kgvl kgvl.flow_t run data get storage flow:main Stack[-1].0
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1K
scoreboard players remove #kgvl kgvl.flow_t 2
execute store result score #kgvl kgvl.flow_1L run function flow_main:1z
execute store result score #kgvl kgvl.flow_t run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1K run data get storage flow:main Stack[-1].1
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1M = #kgvl kgvl.flow_1K
scoreboard players operation #kgvl kgvl.flow_1M += #kgvl kgvl.flow_1L
return run scoreboard players operation #kgvl kgvl.flow_1M += #kgvl kgvl.flow_t
