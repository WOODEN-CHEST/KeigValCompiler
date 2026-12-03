data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_s
scoreboard players remove #kgvl kgvl.flow_s 1
execute store result score #kgvl kgvl.flow_1A run function flow_main:22
execute store result score #kgvl kgvl.flow_s run data get storage flow:main Stack[-1].0
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1A
scoreboard players remove #kgvl kgvl.flow_s 2
execute store result score #kgvl kgvl.flow_1B run function flow_main:22
execute store result score #kgvl kgvl.flow_s run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1A run data get storage flow:main Stack[-1].1
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1C = #kgvl kgvl.flow_1A
scoreboard players operation #kgvl kgvl.flow_1C += #kgvl kgvl.flow_1B
return run scoreboard players operation #kgvl kgvl.flow_1C += #kgvl kgvl.flow_s
