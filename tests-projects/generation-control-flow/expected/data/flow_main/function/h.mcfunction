scoreboard players set #kgvl kgvl.flow_Q 0
scoreboard players set #kgvl kgvl.flow_R 0
function flow_main:i
scoreboard players add #kgvl kgvl.flow_R 1000
function flow_main:k
scoreboard players operation #kgvl kgvl.flow_S = #kgvl kgvl.flow_R
scoreboard players operation #kgvl kgvl.flow_S *= #kgvl kgvl.flow_T
return run scoreboard players operation #kgvl kgvl.flow_S += #kgvl kgvl.flow_Q
