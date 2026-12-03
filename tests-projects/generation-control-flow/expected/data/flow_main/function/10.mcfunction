execute if score #kgvl kgvl.flow_13 = #kgvl kgvl.flow_d run return run function flow_main:11
scoreboard players operation #kgvl kgvl.flow_16 = #kgvl kgvl.flow_d
scoreboard players add #kgvl kgvl.flow_16 2
execute if score #kgvl kgvl.flow_13 = #kgvl kgvl.flow_16 run return run function flow_main:12
scoreboard players operation #kgvl kgvl.flow_16 = #kgvl kgvl.flow_d
scoreboard players add #kgvl kgvl.flow_16 1
execute if score #kgvl kgvl.flow_13 = #kgvl kgvl.flow_16 run return run function flow_main:13
scoreboard players add #kgvl kgvl.flow_12 1
