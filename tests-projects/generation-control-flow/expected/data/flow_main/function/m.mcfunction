scoreboard players set #kgvl kgvl.flow_S 0
scoreboard players set #kgvl kgvl.flow_T 0
scoreboard players set #kgvl kgvl.flow_U 12
function flow_main:n
return run scoreboard players get #kgvl kgvl.flow_S
