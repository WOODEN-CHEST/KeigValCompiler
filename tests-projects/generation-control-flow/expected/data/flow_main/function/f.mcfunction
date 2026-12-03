execute if score #kgvl kgvl.flow_5 matches 31.. run scoreboard players set #kgvl kgvl.flow_5 30
scoreboard players set #kgvl kgvl.flow_M 0
scoreboard players set #kgvl kgvl.flow_N 0
function flow_main:g
scoreboard players operation #kgvl kgvl.flow_O = #kgvl kgvl.flow_N
scoreboard players operation #kgvl kgvl.flow_O *= #kgvl kgvl.flow_P
return run scoreboard players operation #kgvl kgvl.flow_O += #kgvl kgvl.flow_M
