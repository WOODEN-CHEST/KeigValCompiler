function flow_main:3
scoreboard players operation #kgvl kgvl.flow_B *= #kgvl kgvl.flow_C
function flow_main:4
scoreboard players add #kgvl kgvl.flow_B 1
execute if score #kgvl kgvl.flow_0 matches 0 run return 100
execute if score #kgvl kgvl.flow_0 matches 1 run return 101
execute if score #kgvl kgvl.flow_0 matches 1001.. run return run function flow_main:6
return run scoreboard players get #kgvl kgvl.flow_B
