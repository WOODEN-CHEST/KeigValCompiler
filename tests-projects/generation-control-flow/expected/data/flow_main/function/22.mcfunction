execute unless score #kgvl kgvl.flow_1G matches ..2 run return 0
data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_u
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1F
execute store result storage flow:main Stack[-1].2 int 1 run scoreboard players get #kgvl kgvl.flow_1G
scoreboard players remove #kgvl kgvl.flow_u 1
execute store result score #kgvl kgvl.flow_1H run function flow_main:21
execute store result score #kgvl kgvl.flow_u run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1F run data get storage flow:main Stack[-1].1
execute store result score #kgvl kgvl.flow_1G run data get storage flow:main Stack[-1].2
execute if score #kgvl kgvl.flow_1H matches 6.. if score #kgvl kgvl.flow_1G matches 1 run return run function flow_main:23
scoreboard players operation #kgvl kgvl.flow_1I = #kgvl kgvl.flow_1H
execute store result storage flow:main Stack[-1].3 int 1 run scoreboard players get #kgvl kgvl.flow_1I
scoreboard players remove #kgvl kgvl.flow_u 2
execute store result score #kgvl kgvl.flow_1J run function flow_main:21
execute store result score #kgvl kgvl.flow_u run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1F run data get storage flow:main Stack[-1].1
execute store result score #kgvl kgvl.flow_1G run data get storage flow:main Stack[-1].2
execute store result score #kgvl kgvl.flow_1I run data get storage flow:main Stack[-1].3
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1I += #kgvl kgvl.flow_1J
scoreboard players operation #kgvl kgvl.flow_1F += #kgvl kgvl.flow_1I
scoreboard players add #kgvl kgvl.flow_1G 1
function flow_main:22
