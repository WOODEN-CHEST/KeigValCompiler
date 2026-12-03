execute if score #kgvl kgvl.flow_q matches 13.. run scoreboard players set #kgvl kgvl.flow_q 12
execute if score #kgvl kgvl.flow_q matches ..0 run return 0
scoreboard players operation #kgvl kgvl.flow_1w = #kgvl kgvl.flow_q
scoreboard players operation #kgvl kgvl.flow_1w *= #kgvl kgvl.flow_D
data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_q
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1w
scoreboard players remove #kgvl kgvl.flow_q 1
execute store result score #kgvl kgvl.flow_1x run function flow_main:20
execute store result score #kgvl kgvl.flow_q run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1w run data get storage flow:main Stack[-1].1
execute if score #kgvl kgvl.flow_1x matches 101.. run return run function flow_main:21
scoreboard players remove #kgvl kgvl.flow_q 2
execute store result score #kgvl kgvl.flow_1y run function flow_main:20
execute store result score #kgvl kgvl.flow_q run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1w run data get storage flow:main Stack[-1].1
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1y += #kgvl kgvl.flow_1w
scoreboard players operation #kgvl kgvl.flow_1z = #kgvl kgvl.flow_1y
return run scoreboard players operation #kgvl kgvl.flow_1z += #kgvl kgvl.flow_q
