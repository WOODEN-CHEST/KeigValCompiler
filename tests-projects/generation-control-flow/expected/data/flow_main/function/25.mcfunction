execute unless score #kgvl kgvl.flow_1E matches ..2 run return 0
data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_u
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1D
execute store result storage flow:main Stack[-1].2 int 1 run scoreboard players get #kgvl kgvl.flow_1E
scoreboard players remove #kgvl kgvl.flow_u 1
execute store result score #kgvl kgvl.flow_1F run function flow_main:24
execute store result score #kgvl kgvl.flow_u run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1D run data get storage flow:main Stack[-1].1
execute store result score #kgvl kgvl.flow_1E run data get storage flow:main Stack[-1].2
execute if score #kgvl kgvl.flow_1F matches 6.. if score #kgvl kgvl.flow_1E matches 1 run return run function flow_main:26
scoreboard players operation #kgvl kgvl.flow_1G = #kgvl kgvl.flow_1F
execute store result storage flow:main Stack[-1].3 int 1 run scoreboard players get #kgvl kgvl.flow_1G
scoreboard players remove #kgvl kgvl.flow_u 2
execute store result score #kgvl kgvl.flow_1H run function flow_main:24
execute store result score #kgvl kgvl.flow_u run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1D run data get storage flow:main Stack[-1].1
execute store result score #kgvl kgvl.flow_1E run data get storage flow:main Stack[-1].2
execute store result score #kgvl kgvl.flow_1G run data get storage flow:main Stack[-1].3
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1G += #kgvl kgvl.flow_1H
scoreboard players operation #kgvl kgvl.flow_1D += #kgvl kgvl.flow_1G
scoreboard players add #kgvl kgvl.flow_1E 1
function flow_main:25
