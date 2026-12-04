scoreboard players set #kgvl kgvl.flow_L 2
execute if score #kgvl kgvl.flow_1 matches 1.. run scoreboard players set #kgvl kgvl.flow_L 1
scoreboard players operation #kgvl kgvl.flow_L *= #kgvl kgvl.flow_M
function flow_main:3
scoreboard players add #kgvl kgvl.flow_L 1
execute if score #kgvl kgvl.flow_1 matches 0 run return 100
execute if score #kgvl kgvl.flow_1 matches 1 run return 101
execute if score #kgvl kgvl.flow_1 matches 1001.. run return run function flow_main:5
return run scoreboard players get #kgvl kgvl.flow_L
