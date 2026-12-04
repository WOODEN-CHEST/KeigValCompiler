scoreboard players set #kgvl kgvl.flow_Q 1
execute if function flow_main:7 run return run scoreboard players get #kgvl kgvl.flow_R
scoreboard players operation #kgvl kgvl.flow_S = #kgvl kgvl.flow_Q
return run scoreboard players operation #kgvl kgvl.flow_S += #kgvl kgvl.flow_3
