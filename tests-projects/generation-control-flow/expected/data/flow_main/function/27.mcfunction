scoreboard players set #kgvl kgvl.flow_1T 0
execute unless score #kgvl kgvl.flow_y matches 1.. run scoreboard players set #kgvl kgvl.flow_1T 1
function flow_main:28
return run scoreboard players get #kgvl kgvl.flow_1T
