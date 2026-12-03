scoreboard players operation #kgvl kgvl.flow_1s = #kgvl kgvl.flow_m
scoreboard players remove #kgvl kgvl.flow_1s 5
execute store result score #kgvl kgvl.flow_1u run function flow_main:1w
scoreboard players operation #kgvl kgvl.flow_1p = #kgvl kgvl.flow_1u
