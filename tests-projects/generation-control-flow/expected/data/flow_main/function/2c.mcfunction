scoreboard players set #kgvl kgvl.flow_1K 0
scoreboard players operation #kgvl kgvl.flow_1q = #kgvl kgvl.flow_z
execute if function flow_main:1z run scoreboard players add #kgvl kgvl.flow_1K 1
scoreboard players operation #kgvl kgvl.flow_1q = #kgvl kgvl.flow_z
scoreboard players remove #kgvl kgvl.flow_1q 3
function flow_main:2d
scoreboard players operation #kgvl kgvl.flow_1q = #kgvl kgvl.flow_z
scoreboard players add #kgvl kgvl.flow_1q 2
execute store result score #kgvl kgvl.flow_1L run function flow_main:1z
execute if score #kgvl kgvl.flow_1L matches 1 run scoreboard players add #kgvl kgvl.flow_1K 100
scoreboard players operation #kgvl kgvl.flow_1M = #kgvl kgvl.flow_z
function flow_main:2e
scoreboard players operation #kgvl kgvl.flow_1N = #kgvl kgvl.flow_1K
function flow_main:2f
return run scoreboard players operation #kgvl kgvl.flow_1N += #kgvl kgvl.flow_1O
