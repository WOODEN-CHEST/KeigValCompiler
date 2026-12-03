scoreboard players set #kgvl kgvl.flow_1R 2
execute if score #kgvl kgvl.flow_B matches ..-4 run scoreboard players set #kgvl kgvl.flow_1R 1
execute if score #kgvl kgvl.flow_B matches 4.. run scoreboard players set #kgvl kgvl.flow_1R 1
scoreboard players operation #kgvl kgvl.flow_1S = #kgvl kgvl.flow_1R
scoreboard players operation #kgvl kgvl.flow_1S += #kgvl kgvl.flow_B
function flow_main:2d
scoreboard players operation #kgvl kgvl.flow_1T = #kgvl kgvl.flow_B
function flow_main:2e
scoreboard players operation #kgvl kgvl.flow_1s = #kgvl kgvl.flow_B
function flow_main:2f
scoreboard players set #kgvl kgvl.flow_1U 0
execute if function flow_main:2g run return run scoreboard players get #kgvl kgvl.flow_1V
scoreboard players operation #kgvl kgvl.flow_1W = #kgvl kgvl.flow_1R
scoreboard players operation #kgvl kgvl.flow_1W *= #kgvl kgvl.flow_1X
scoreboard players operation #kgvl kgvl.flow_1Y = #kgvl kgvl.flow_1S
scoreboard players operation #kgvl kgvl.flow_1Y *= #kgvl kgvl.flow_1Z
scoreboard players operation #kgvl kgvl.flow_1W += #kgvl kgvl.flow_1Y
scoreboard players operation #kgvl kgvl.flow_20 = #kgvl kgvl.flow_1T
scoreboard players operation #kgvl kgvl.flow_20 *= #kgvl kgvl.flow_E
scoreboard players operation #kgvl kgvl.flow_1W += #kgvl kgvl.flow_20
return run scoreboard players operation #kgvl kgvl.flow_1W += #kgvl kgvl.flow_21
