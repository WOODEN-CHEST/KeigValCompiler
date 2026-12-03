execute unless score #kgvl kgvl.flow_T < #kgvl kgvl.flow_U run return 0
execute if score #kgvl kgvl.flow_T = #kgvl kgvl.flow_9 run return run function flow_main:o
scoreboard players operation #kgvl kgvl.flow_S *= #kgvl kgvl.flow_N
scoreboard players operation #kgvl kgvl.flow_S += #kgvl kgvl.flow_T
scoreboard players operation #kgvl kgvl.flow_S -= #kgvl kgvl.flow_U
scoreboard players operation #kgvl kgvl.flow_V = #kgvl kgvl.flow_U
scoreboard players operation #kgvl kgvl.flow_V -= #kgvl kgvl.flow_T
execute if score #kgvl kgvl.flow_V matches 4 if function flow_main:p run return 0
execute if score #kgvl kgvl.flow_S matches 100001.. run return 0
scoreboard players add #kgvl kgvl.flow_T 1
scoreboard players remove #kgvl kgvl.flow_U 1
function flow_main:n
