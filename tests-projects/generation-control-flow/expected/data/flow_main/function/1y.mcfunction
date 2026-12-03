execute if score #kgvl kgvl.flow_1t matches 0 run return 0
scoreboard players operation #kgvl kgvl.flow_o = #kgvl kgvl.flow_1t
scoreboard players remove #kgvl kgvl.flow_o 1
execute unless function flow_main:1w run return 0
return 1
