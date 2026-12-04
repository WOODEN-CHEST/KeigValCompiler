execute if score #kgvl kgvl.flow_1b = #kgvl kgvl.flow_e run return run function flow_main:11
scoreboard players operation #kgvl kgvl.flow_1e = #kgvl kgvl.flow_e
scoreboard players add #kgvl kgvl.flow_1e 2
execute if score #kgvl kgvl.flow_1b = #kgvl kgvl.flow_1e run return run function flow_main:12
scoreboard players operation #kgvl kgvl.flow_1e = #kgvl kgvl.flow_e
scoreboard players add #kgvl kgvl.flow_1e 1
execute if score #kgvl kgvl.flow_1b = #kgvl kgvl.flow_1e run return run function flow_main:13
scoreboard players add #kgvl kgvl.flow_1a 1
