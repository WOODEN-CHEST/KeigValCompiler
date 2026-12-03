scoreboard players set #kgvl kgvl.flow_U 0
scoreboard players set #kgvl kgvl.flow_V 0
scoreboard players set #kgvl kgvl.flow_W 12
function flow_main:m
return run scoreboard players get #kgvl kgvl.flow_U
