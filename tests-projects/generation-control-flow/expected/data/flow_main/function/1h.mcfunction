execute if score #kgvl kgvl.flow_1p matches 1 run return run function flow_main:1i
scoreboard players set #kgvl kgvl.flow_1u 0
scoreboard players operation #kgvl kgvl.flow_1u -= #kgvl kgvl.flow_1o
execute store result score #kgvl kgvl.flow_1t run function flow_main:1k
