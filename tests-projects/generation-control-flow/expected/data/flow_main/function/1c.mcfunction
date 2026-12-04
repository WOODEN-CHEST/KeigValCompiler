scoreboard players add #kgvl kgvl.flow_1l 1
scoreboard players operation #kgvl kgvl.flow_1n = #kgvl kgvl.flow_i
scoreboard players add #kgvl kgvl.flow_1n 20
execute if score #kgvl kgvl.flow_1l > #kgvl kgvl.flow_1n run return run function flow_main:1d
execute if score #kgvl kgvl.flow_1l matches 41.. run return run function flow_main:1e
return run function flow_main:1c
