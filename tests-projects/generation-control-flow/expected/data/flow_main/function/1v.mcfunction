execute if score #kgvl kgvl.flow_1v matches 0 run return 0
scoreboard players operation #kgvl kgvl.flow_o = #kgvl kgvl.flow_1v
scoreboard players remove #kgvl kgvl.flow_o 1
execute unless function flow_main:1t run return 0
return 1
