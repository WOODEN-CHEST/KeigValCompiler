execute unless score #kgvl kgvl.flow_1O matches ..2 run return 0
data modify storage flow:main Stack append value {}
execute store result storage flow:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.flow_v
execute store result storage flow:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.flow_1N
execute store result storage flow:main Stack[-1].2 int 1 run scoreboard players get #kgvl kgvl.flow_1O
scoreboard players remove #kgvl kgvl.flow_v 1
execute store result score #kgvl kgvl.flow_1P run function flow_main:21
execute store result score #kgvl kgvl.flow_v run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1N run data get storage flow:main Stack[-1].1
execute store result score #kgvl kgvl.flow_1O run data get storage flow:main Stack[-1].2
execute if score #kgvl kgvl.flow_1P matches 6.. if score #kgvl kgvl.flow_1O matches 1 run return run function flow_main:23
scoreboard players operation #kgvl kgvl.flow_1Q = #kgvl kgvl.flow_1P
execute store result storage flow:main Stack[-1].3 int 1 run scoreboard players get #kgvl kgvl.flow_1Q
scoreboard players remove #kgvl kgvl.flow_v 2
execute store result score #kgvl kgvl.flow_1R run function flow_main:21
execute store result score #kgvl kgvl.flow_v run data get storage flow:main Stack[-1].0
execute store result score #kgvl kgvl.flow_1N run data get storage flow:main Stack[-1].1
execute store result score #kgvl kgvl.flow_1O run data get storage flow:main Stack[-1].2
execute store result score #kgvl kgvl.flow_1Q run data get storage flow:main Stack[-1].3
data remove storage flow:main Stack[-1]
scoreboard players operation #kgvl kgvl.flow_1Q += #kgvl kgvl.flow_1R
scoreboard players operation #kgvl kgvl.flow_1N += #kgvl kgvl.flow_1Q
scoreboard players add #kgvl kgvl.flow_1O 1
function flow_main:22
