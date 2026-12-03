scoreboard players set #kgvl kgvl.flow_I 1
execute if function flow_main:7 run return run scoreboard players get #kgvl kgvl.flow_J
scoreboard players operation #kgvl kgvl.flow_K = #kgvl kgvl.flow_I
return run scoreboard players operation #kgvl kgvl.flow_K += #kgvl kgvl.flow_2
