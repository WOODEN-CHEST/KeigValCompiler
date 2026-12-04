execute unless score #kgvl kgvl.flow_22 matches ..2 run return 0
execute if score #kgvl kgvl.flow_22 = #kgvl kgvl.flow_C if function flow_main:2h run return 1
scoreboard players operation #kgvl kgvl.flow_1Z += #kgvl kgvl.flow_22
scoreboard players add #kgvl kgvl.flow_22 1
return run function flow_main:2g
