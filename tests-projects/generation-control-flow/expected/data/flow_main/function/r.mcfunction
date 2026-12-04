scoreboard players set #kgvl kgvl.flow_16 0
scoreboard players set #kgvl kgvl.flow_17 1
scoreboard players set #kgvl kgvl.flow_18 0
function flow_main:s
return run scoreboard players get #kgvl kgvl.flow_16
