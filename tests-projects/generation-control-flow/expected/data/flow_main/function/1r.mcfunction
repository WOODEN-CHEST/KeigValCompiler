scoreboard players operation #kgvl kgvl.flow_1s = #kgvl kgvl.flow_1o
scoreboard players operation #kgvl kgvl.flow_1s -= #kgvl kgvl.flow_m
execute store result score #kgvl kgvl.flow_1u run function flow_main:1w
scoreboard players operation #kgvl kgvl.flow_1p = #kgvl kgvl.flow_1u
