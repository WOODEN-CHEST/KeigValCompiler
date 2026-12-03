data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_s
scoreboard players remove #kgvl kgvl.flow_s 1
execute store result score #kgvl kgvl.flow_1C run function flow_main:1z
execute store result score #kgvl kgvl.flow_s run data get storage flow:main Stack[-1].0
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1C
scoreboard players remove #kgvl kgvl.flow_s 2
execute store result score #kgvl kgvl.flow_1D run function flow_main:1z
execute store result score #kgvl kgvl.flow_s run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1C run data get storage flow:main Stack[-1].1
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1E = #kgvl kgvl.flow_1C
scoreboard players operation #kgvl kgvl.flow_1E += #kgvl kgvl.flow_1D
return run scoreboard players operation #kgvl kgvl.flow_1E += #kgvl kgvl.flow_s
