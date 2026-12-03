scoreboard players set #kgvl kgvl.flow_W 0
scoreboard players set #kgvl kgvl.flow_X 1
scoreboard players set #kgvl kgvl.flow_Y 0
function flow_main:t
return run scoreboard players get #kgvl kgvl.flow_W
