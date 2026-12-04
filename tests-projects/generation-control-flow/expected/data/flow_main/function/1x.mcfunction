execute if score #kgvl kgvl.flow_r matches 13.. run scoreboard players set #kgvl kgvl.flow_r 12
execute if score #kgvl kgvl.flow_r matches ..0 run return 0
scoreboard players operation #kgvl kgvl.flow_1G = #kgvl kgvl.flow_r
scoreboard players operation #kgvl kgvl.flow_1G *= #kgvl kgvl.flow_N
data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_r
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1G
scoreboard players remove #kgvl kgvl.flow_r 1
execute store result score #kgvl kgvl.flow_1H run function flow_main:1x
execute store result score #kgvl kgvl.flow_r run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1G run data get storage flow:main Stack[-1].1
execute if score #kgvl kgvl.flow_1H matches 101.. run return run function flow_main:1y
scoreboard players remove #kgvl kgvl.flow_r 2
execute store result score #kgvl kgvl.flow_1I run function flow_main:1x
execute store result score #kgvl kgvl.flow_r run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1G run data get storage flow:main Stack[-1].1
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1I += #kgvl kgvl.flow_1G
scoreboard players operation #kgvl kgvl.flow_1J = #kgvl kgvl.flow_1I
return run scoreboard players operation #kgvl kgvl.flow_1J += #kgvl kgvl.flow_r
