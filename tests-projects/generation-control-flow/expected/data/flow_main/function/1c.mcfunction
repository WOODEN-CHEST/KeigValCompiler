scoreboard players add #kgvl kgvl.flow_1d 1
scoreboard players operation #kgvl kgvl.flow_1f = #kgvl kgvl.flow_h
scoreboard players add #kgvl kgvl.flow_1f 20
execute if score #kgvl kgvl.flow_1d > #kgvl kgvl.flow_1f run return run function flow_main:1d
execute if score #kgvl kgvl.flow_1d matches 41.. run return run function flow_main:1e
return run function flow_main:1c
