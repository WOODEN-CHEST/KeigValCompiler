execute unless score #kgvl kgvl.flow_1U matches ..2 run return 0
execute if score #kgvl kgvl.flow_1U = #kgvl kgvl.flow_B if function flow_main:2h run return 1
scoreboard players operation #kgvl kgvl.flow_1R += #kgvl kgvl.flow_1U
scoreboard players add #kgvl kgvl.flow_1U 1
return run function flow_main:2g
