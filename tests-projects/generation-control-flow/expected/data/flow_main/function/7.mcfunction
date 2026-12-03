scoreboard players set #kgvl kgvl.flow_G 1
execute if function flow_main:8 run return run scoreboard players get #kgvl kgvl.flow_H
scoreboard players operation #kgvl kgvl.flow_I = #kgvl kgvl.flow_G
return run scoreboard players operation #kgvl kgvl.flow_I += #kgvl kgvl.flow_2
