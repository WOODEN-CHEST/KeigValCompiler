execute if score #kgvl kgvl.flow_u matches 6.. run scoreboard players set #kgvl kgvl.flow_u 5
execute if score #kgvl kgvl.flow_u matches ..0 run return 1
scoreboard players set #kgvl kgvl.flow_1D 0
scoreboard players set #kgvl kgvl.flow_1E 0
function flow_main:25
return run scoreboard players get #kgvl kgvl.flow_1D
