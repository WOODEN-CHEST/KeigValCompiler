execute if score #kgvl kgvl.flow_6 matches 31.. run scoreboard players set #kgvl kgvl.flow_6 30
scoreboard players set #kgvl kgvl.flow_U 0
scoreboard players set #kgvl kgvl.flow_V 0
function flow_main:g
scoreboard players operation #kgvl kgvl.flow_W = #kgvl kgvl.flow_V
scoreboard players operation #kgvl kgvl.flow_W *= #kgvl kgvl.flow_X
return run scoreboard players operation #kgvl kgvl.flow_W += #kgvl kgvl.flow_U
