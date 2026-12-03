execute unless score #kgvl kgvl.flow_V < #kgvl kgvl.flow_W run return 0
execute if score #kgvl kgvl.flow_V = #kgvl kgvl.flow_9 run return run function flow_main:n
scoreboard players operation #kgvl kgvl.flow_U *= #kgvl kgvl.flow_P
scoreboard players operation #kgvl kgvl.flow_U += #kgvl kgvl.flow_V
scoreboard players operation #kgvl kgvl.flow_U -= #kgvl kgvl.flow_W
scoreboard players operation #kgvl kgvl.flow_X = #kgvl kgvl.flow_W
scoreboard players operation #kgvl kgvl.flow_X -= #kgvl kgvl.flow_V
execute if score #kgvl kgvl.flow_X matches 4 if function flow_main:o run return 0
execute if score #kgvl kgvl.flow_U matches 100001.. run return 0
scoreboard players add #kgvl kgvl.flow_V 1
scoreboard players remove #kgvl kgvl.flow_W 1
function flow_main:m
