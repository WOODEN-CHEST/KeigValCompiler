execute if score #kgvl kgvl.flow_v matches 6.. run scoreboard players set #kgvl kgvl.flow_v 5
execute if score #kgvl kgvl.flow_v matches ..0 run return 1
scoreboard players set #kgvl kgvl.flow_1N 0
scoreboard players set #kgvl kgvl.flow_1O 0
function flow_main:22
return run scoreboard players get #kgvl kgvl.flow_1N
