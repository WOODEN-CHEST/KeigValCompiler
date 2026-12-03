scoreboard players set #kgvl kgvl.flow_Y 0
scoreboard players set #kgvl kgvl.flow_Z 1
scoreboard players set #kgvl kgvl.flow_10 0
function flow_main:s
return run scoreboard players get #kgvl kgvl.flow_Y
