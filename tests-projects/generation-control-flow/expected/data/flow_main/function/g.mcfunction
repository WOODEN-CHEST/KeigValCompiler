execute if score #kgvl kgvl.flow_5 matches 31.. run scoreboard players set #kgvl kgvl.flow_5 30
scoreboard players set #kgvl kgvl.flow_K 0
scoreboard players set #kgvl kgvl.flow_L 0
function flow_main:h
scoreboard players operation #kgvl kgvl.flow_M = #kgvl kgvl.flow_L
scoreboard players operation #kgvl kgvl.flow_M *= #kgvl kgvl.flow_N
return run scoreboard players operation #kgvl kgvl.flow_M += #kgvl kgvl.flow_K
