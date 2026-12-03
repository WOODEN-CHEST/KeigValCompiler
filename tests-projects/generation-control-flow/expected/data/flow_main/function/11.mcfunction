execute if score #kgvl kgvl.flow_11 = #kgvl kgvl.flow_d run return run function flow_main:12
scoreboard players operation #kgvl kgvl.flow_14 = #kgvl kgvl.flow_d
scoreboard players add #kgvl kgvl.flow_14 2
execute if score #kgvl kgvl.flow_11 = #kgvl kgvl.flow_14 run return run function flow_main:13
scoreboard players operation #kgvl kgvl.flow_14 = #kgvl kgvl.flow_d
scoreboard players add #kgvl kgvl.flow_14 1
execute if score #kgvl kgvl.flow_11 = #kgvl kgvl.flow_14 run return run function flow_main:14
scoreboard players add #kgvl kgvl.flow_10 1
