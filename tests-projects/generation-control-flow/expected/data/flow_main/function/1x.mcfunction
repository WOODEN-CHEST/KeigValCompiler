execute if score #kgvl kgvl.flow_q matches 13.. run scoreboard players set #kgvl kgvl.flow_q 12
execute if score #kgvl kgvl.flow_q matches ..0 run return 0
scoreboard players operation #kgvl kgvl.flow_1y = #kgvl kgvl.flow_q
scoreboard players operation #kgvl kgvl.flow_1y *= #kgvl kgvl.flow_F
data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_q
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1y
scoreboard players remove #kgvl kgvl.flow_q 1
execute store result score #kgvl kgvl.flow_1z run function flow_main:1x
execute store result score #kgvl kgvl.flow_q run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1y run data get storage flow:main Stack[-1].1
execute if score #kgvl kgvl.flow_1z matches 101.. run return run function flow_main:1y
scoreboard players remove #kgvl kgvl.flow_q 2
execute store result score #kgvl kgvl.flow_1A run function flow_main:1x
execute store result score #kgvl kgvl.flow_q run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1y run data get storage flow:main Stack[-1].1
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1A += #kgvl kgvl.flow_1y
scoreboard players operation #kgvl kgvl.flow_1B = #kgvl kgvl.flow_1A
return run scoreboard players operation #kgvl kgvl.flow_1B += #kgvl kgvl.flow_q
