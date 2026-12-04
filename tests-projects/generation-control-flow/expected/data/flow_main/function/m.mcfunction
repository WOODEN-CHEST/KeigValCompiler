execute unless score #kgvl kgvl.flow_13 < #kgvl kgvl.flow_14 run return 0
execute if score #kgvl kgvl.flow_13 = #kgvl kgvl.flow_a run return run function flow_main:n
scoreboard players operation #kgvl kgvl.flow_12 *= #kgvl kgvl.flow_X
scoreboard players operation #kgvl kgvl.flow_12 += #kgvl kgvl.flow_13
scoreboard players operation #kgvl kgvl.flow_12 -= #kgvl kgvl.flow_14
scoreboard players operation #kgvl kgvl.flow_15 = #kgvl kgvl.flow_14
scoreboard players operation #kgvl kgvl.flow_15 -= #kgvl kgvl.flow_13
execute if score #kgvl kgvl.flow_15 matches 4 if function flow_main:o run return 0
execute if score #kgvl kgvl.flow_12 matches 100001.. run return 0
scoreboard players add #kgvl kgvl.flow_13 1
scoreboard players remove #kgvl kgvl.flow_14 1
function flow_main:m
