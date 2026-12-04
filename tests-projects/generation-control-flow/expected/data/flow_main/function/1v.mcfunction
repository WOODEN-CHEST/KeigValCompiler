execute if score #kgvl kgvl.flow_1D matches 0 run return 0
scoreboard players operation #kgvl kgvl.flow_p = #kgvl kgvl.flow_1D
scoreboard players remove #kgvl kgvl.flow_p 1
execute unless function flow_main:1t run return 0
return 1
