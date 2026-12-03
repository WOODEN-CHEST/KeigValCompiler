scoreboard players set #kgvl kgvl.flow_1M 0
scoreboard players operation #kgvl kgvl.flow_1s = #kgvl kgvl.flow_z
execute if function flow_main:1w run scoreboard players add #kgvl kgvl.flow_1M 1
scoreboard players operation #kgvl kgvl.flow_1s = #kgvl kgvl.flow_z
scoreboard players remove #kgvl kgvl.flow_1s 3
function flow_main:2a
scoreboard players operation #kgvl kgvl.flow_1s = #kgvl kgvl.flow_z
scoreboard players add #kgvl kgvl.flow_1s 2
execute store result score #kgvl kgvl.flow_1N run function flow_main:1w
execute if score #kgvl kgvl.flow_1N matches 1 run scoreboard players add #kgvl kgvl.flow_1M 100
scoreboard players operation #kgvl kgvl.flow_1O = #kgvl kgvl.flow_z
function flow_main:2b
scoreboard players operation #kgvl kgvl.flow_1P = #kgvl kgvl.flow_1M
scoreboard players set #kgvl kgvl.flow_1Q 0
execute if score #kgvl kgvl.flow_1N matches 1 run scoreboard players set #kgvl kgvl.flow_1Q 1
return run scoreboard players operation #kgvl kgvl.flow_1P += #kgvl kgvl.flow_1Q
