scoreboard players set #kgvl kgvl.flow_1J 0
execute unless score #kgvl kgvl.flow_x matches 1.. run scoreboard players set #kgvl kgvl.flow_1J 1
function flow_main:2b
return run scoreboard players get #kgvl kgvl.flow_1J
