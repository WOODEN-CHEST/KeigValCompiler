scoreboard players set #kgvl kgvl.flow_1Z 2
execute if score #kgvl kgvl.flow_C matches ..-4 run scoreboard players set #kgvl kgvl.flow_1Z 1
execute if score #kgvl kgvl.flow_C matches 4.. run scoreboard players set #kgvl kgvl.flow_1Z 1
scoreboard players operation #kgvl kgvl.flow_20 = #kgvl kgvl.flow_1Z
scoreboard players operation #kgvl kgvl.flow_20 += #kgvl kgvl.flow_C
function flow_main:2d
scoreboard players operation #kgvl kgvl.flow_21 = #kgvl kgvl.flow_C
function flow_main:2e
scoreboard players operation #kgvl kgvl.flow_1A = #kgvl kgvl.flow_C
function flow_main:2f
scoreboard players set #kgvl kgvl.flow_22 0
execute if function flow_main:2g run return run scoreboard players get #kgvl kgvl.flow_23
scoreboard players operation #kgvl kgvl.flow_24 = #kgvl kgvl.flow_1Z
scoreboard players operation #kgvl kgvl.flow_24 *= #kgvl kgvl.flow_25
scoreboard players operation #kgvl kgvl.flow_26 = #kgvl kgvl.flow_20
scoreboard players operation #kgvl kgvl.flow_26 *= #kgvl kgvl.flow_27
scoreboard players operation #kgvl kgvl.flow_24 += #kgvl kgvl.flow_26
scoreboard players operation #kgvl kgvl.flow_28 = #kgvl kgvl.flow_21
scoreboard players operation #kgvl kgvl.flow_28 *= #kgvl kgvl.flow_M
scoreboard players operation #kgvl kgvl.flow_24 += #kgvl kgvl.flow_28
return run scoreboard players operation #kgvl kgvl.flow_24 += #kgvl kgvl.flow_29
